namespace HSquare.Web.Data;

/// <summary>
/// A payment form opened from the Payment Entry page has ?from=entry in its address. The form keeps it in a hidden field
/// (Views/Shared/_FromEntry.cshtml), so after Save and Cancel the user is back on Payment Entry.
/// </summary>
public static class EntryReturn
{
    public const string Field = "from", Value = "entry";

    public static bool FromEntry(this HttpContext c) =>
        c.Request.Query[Field] == Value || (c.Request.HasFormContentType && c.Request.Form[Field] == Value);
}
