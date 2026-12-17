using Observer.ControlCenter.Services;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;

internal static class Program
{
    // Keep only a per-process keyed fingerprint and the reply, never the request (it can contain credentials).
    private static readonly byte[] SessionKey = RandomNumberGenerator.GetBytes(32);
    private sealed record Answer(byte[] Fingerprint, object Reply);

    static async Task<int> Main(string[] args)
    {
        if(args.Length!=2 || !Guid.TryParseExact(args[0],"N",out _) || !int.TryParse(args[1],out int pid)) return 2;
        using var parent=Process.GetProcessById(pid);
        using var stop=new CancellationTokenSource();
        parent.EnableRaisingEvents=true;
        parent.Exited+=(_,_)=>stop.Cancel();
        if(parent.HasExited)return 0;
        _ = Task.Run(async () => {
            try { await Console.In.ReadToEndAsync(stop.Token); if(!stop.IsCancellationRequested)stop.Cancel(); }
            catch(OperationCanceledException) { }
        });
        var workspace=new Workspace();
        var seen=new Dictionary<Guid,Answer>();
        try
        {
            while(!stop.IsCancellationRequested)
            {
                using var pipe=LocalPipe.Create("Observer28-"+args[0]);
                await pipe.WaitForConnectionAsync(stop.Token);
                if(!LocalPipe.IsOwner(pipe,parent))continue;
                try { await Serve(pipe,workspace,seen,stop.Token); }
                catch(Exception ex) when(ex is IOException or JsonException or InvalidDataException or InvalidOperationException or FormatException or ArgumentException) { }
            }
        }
        catch(OperationCanceledException) when(stop.IsCancellationRequested) { }
        finally { await workspace.Stop(); }
        return 0;
    }
    private static async Task Serve(Stream pipe,Workspace ws,Dictionary<Guid,Answer> seen,CancellationToken ct)
    {
        using var session=CancellationTokenSource.CreateLinkedTokenSource(ct);
        var token=session.Token;
        try
        {
            var hello=await Protocol.Read(pipe,token);
            var id=hello["id"]?.GetValue<string>();
            if(hello["command"]?.GetValue<string>()!="hello" || hello["version"]?.GetValue<int>()!=1 || !Guid.TryParse(id,out _))
            {
                await Protocol.Write(pipe,new {id,error=new {code="version",message=UiText.T("IPC v1 is required.","Требуется IPC v1.")}},token);
                return;
            }
            await Protocol.Write(pipe,new {id,version=1,capabilities=Workspace.Commands,snapshot=ws.Snapshot()},token);
            var read=Protocol.Read(pipe,token);
            var changed=ws.Changed.Reader.WaitToReadAsync(token).AsTask();
            while(true)
            {
                await Task.WhenAny(read,changed);
                if(read.IsCompleted)
                {
                    var req=await read;
                    string requestId=req["id"]?.GetValue<string>()??"";
                    if(!Guid.TryParse(requestId,out var key)) throw new InvalidDataException("Invalid request id");
                    string command=req["command"]?.GetValue<string>()??"";
                    if (req["version"]?.GetValue<int>() != 1)
                    {
                        await Protocol.Write(pipe,new {id=requestId,error=new {code="version",message=UiText.T("IPC v1 is required.","Требуется IPC v1.")}},token);
                        return;
                    }
                    bool effect=command is not ("snapshot" or "reports.refresh" or "table.page" or "widgets.target" or "widgets.refresh");
                    object reply;
                    var fingerprint = effect || seen.ContainsKey(key)
                        ? HMACSHA256.HashData(SessionKey,JsonSerializer.SerializeToUtf8Bytes(req)) : Array.Empty<byte>();
                    if(seen.TryGetValue(key,out var prior))
                        reply = CryptographicOperations.FixedTimeEquals(fingerprint,prior.Fingerprint)
                            ? prior.Reply
                            : new {id=requestId,error=new {code="conflict",message=UiText.T("That request ID was already used for a different action.","Идентификатор уже использован для другой команды.")}};
                    else
                    {
                        try
                        {
                            if(req["data"] is not JsonObject data) throw new ArgumentException(UiText.T("Expected a data object.","Ожидается объект data."));
                            reply=new {id=requestId,result=ws.Execute(command,data)};
                        }
                        catch(Exception ex)
                        {
                            string code=ex switch {NotSupportedException=>"unsupported",InvalidOperationException=>"state",IOException=>"io",UnauthorizedAccessException=>"access",_=>"invalid"};
                            reply=new {id=requestId,error=new {code,message=ex.Message.Length>600 ? ex.Message[..600] : ex.Message}};
                        }
                        if(effect){if(seen.Count>=128)seen.Remove(seen.Keys.First());seen[key]=new Answer(fingerprint,reply);}
                    }
                    await Protocol.Write(pipe,reply,token);
                    read=Protocol.Read(pipe,token);
                }
                if(changed.IsCompleted)
                {
                    if(!await changed)return;
                    while(ws.Changed.Reader.TryRead(out _)) { }
                    await Protocol.Write(pipe,new {type="state",snapshot=ws.Snapshot()},token);
                    changed=ws.Changed.Reader.WaitToReadAsync(token).AsTask();
                }
            }
        }
        finally { session.Cancel(); }
    }
}
