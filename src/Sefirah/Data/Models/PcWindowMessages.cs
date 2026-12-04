namespace Sefirah.Data.Models;

public sealed class PcWindowRequest : SocketMessage
{
    public required string RequestId { get; set; }
    public required string Operation { get; set; }
    public string? WindowId { get; set; }
    public string? SessionId { get; set; }
    public bool Landscape { get; set; }
    public string? FrameId { get; set; }
    public double? X { get; set; }
    public double? Y { get; set; }
}

public sealed class PcWindowReply : SocketMessage
{
    public required string RequestId { get; set; }
    public string? Error { get; set; }
    public List<PcWindowEntry>? Windows { get; set; }
    public string? SessionId { get; set; }
    public string? FrameId { get; set; }
    public string? Image { get; set; }
}

public sealed partial record PcWindowEntry(string Id, string Title);
