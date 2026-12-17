namespace Observer.ControlCenter.Services;

internal static class DashboardCsvExport
{
    internal static void CopyReport(string source, string destination, IProgress<int> progress, CancellationToken token)
    {
        string stage = Path.Combine(Path.GetDirectoryName(destination)!, Path.GetRandomFileName());
        using var input = File.OpenRead(source);
        var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (output)
            {
                long total = input.Length;
                byte[] buffer = new byte[128 * 1024];
                int last = -1, count;
                while ((count = input.Read(buffer)) != 0)
                {
                    token.ThrowIfCancellationRequested();
                    output.Write(buffer, 0, count);
                    int percent = (int)(100d * input.Position / total);
                    if (percent != last) { progress.Report(percent); last = percent; }
                }
            }
            token.ThrowIfCancellationRequested();
            File.Move(stage, destination, overwrite:true);
        }
        finally { File.Delete(stage); }
    }
}
