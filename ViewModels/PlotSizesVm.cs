namespace HSquare.Web.ViewModels;

/// <summary>A size to save: what the preview sends back.</summary>
public record PlotSize(int PlotId, decimal Cent, decimal Area);

/// <summary>One row of the uploaded file.</summary>
public class PlotSizeRow
{
    public int FileRow { get; set; }
    public int PlotId { get; set; }
    public string Label { get; set; }
    public string Block { get; set; }
    public decimal? OldCent { get; set; }
    public decimal OldArea { get; set; }
    public decimal? Cent { get; set; }
    public decimal? Area { get; set; }
    /// <summary>Why this row is not saved.</summary>
    public string Problem { get; set; }
    public bool Same => Problem == null && OldCent == Cent && OldArea == Area;
    public bool Ok => Problem == null && !Same;
}

/// <summary>Import sizes. Rows is null until a file is uploaded.</summary>
public class PlotSizesVm
{
    public List<PlotSizeRow> Rows { get; set; }
    /// <summary>Rows of the file with a plot number but no size.</summary>
    public int Empty { get; set; }
    /// <summary>Plots that still have no cent after the import.</summary>
    public List<string> Missing { get; set; } = new();
    public decimal TotalAfter { get; set; }
    public decimal? LandCent { get; set; }
    public string RowsJson { get; set; }
}
