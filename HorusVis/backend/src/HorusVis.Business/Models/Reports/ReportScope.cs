namespace HorusVis.Business.Models.Reports;

/// <summary>
/// The projects a caller may see in reports. Null means every project (administrators).
/// </summary>
public sealed record ReportScope(IReadOnlyCollection<Guid>? ProjectIds);
