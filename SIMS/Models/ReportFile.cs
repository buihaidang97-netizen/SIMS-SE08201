namespace SIMS.Models;

public sealed record ReportFile(byte[] Content, string ContentType, string FileName);
