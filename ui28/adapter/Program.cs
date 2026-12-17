using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Nodes;

internal static class Program
{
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
        var seen=new Dictionary<string,object>();
        try
        {
            while(!stop.IsCancellationRequested)
            {
                using var pipe=LocalPipe.Create("Observer28-"+args[0]);
                await pipe.WaitForConnectionAsync(stop.Token);
                if(!LocalPipe.IsOwner(pipe,parent))continue;
                try { await Serve(pipe,workspace,seen,stop.Token); }
                catch(Exception ex) when(ex is IOException or JsonException or InvalidDataException or InvalidOperationException) { }
            }
        }
        catch(OperationCanceledException) when(stop.IsCancellationRequested) { }
        finally { await workspace.Stop(); }
        return 0;
    }
    private static async Task Serve(Stream pipe,Workspace ws,Dictionary<string,object> seen,CancellationToken ct)
    {
        using var session=CancellationTokenSource.CreateLinkedTokenSource(ct);
        var token=session.Token;
        try
        {
            var hello=await Protocol.Read(pipe,token);
            var id=hello["id"]?.GetValue<string>();
            if(hello["command"]?.GetValue<string>()!="hello" || hello["version"]?.GetValue<int>()!=1 || !Guid.TryParse(id,out _))
            {
                await Protocol.Write(pipe,new {id,error=new {code="version",message="Требуется IPC v1."}},token);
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
                    if(!Guid.TryParse(requestId,out _)) throw new InvalidDataException("Invalid request id");
                    string command=req["command"]?.GetValue<string>()??"";
                    if (req["version"]?.GetValue<int>() != 1)
                    {
                        await Protocol.Write(pipe,new {id=requestId,error=new {code="version",message="Требуется IPC v1."}},token);
                        return;
                    }
                    bool effect=command is not ("snapshot" or "reports.refresh" or "table.page" or "widgets.target" or "widgets.refresh");
                    if(!seen.TryGetValue(requestId,out var reply))
                    {
                        try { reply=new {id=requestId,result=ws.Execute(command,req["data"] as JsonObject ?? new JsonObject())}; }
                        catch(Exception ex)
                        {
                            string code=ex switch {NotSupportedException=>"unsupported",InvalidOperationException=>"state",IOException=>"io",UnauthorizedAccessException=>"access",_=>"invalid"};
                            reply=new {id=requestId,error=new {code,message=ex.Message}};
                        }
                        if(effect){if(seen.Count>=128)seen.Remove(seen.Keys.First());seen[requestId]=reply;}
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
