namespace HSquare.Web.Models;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Accountant = "Accountant";
    public const string Broker = "Broker";

    public const string Finance = "Admin,Accountant";
    public const string FinanceAndBroker = "Admin,Accountant,Broker";

    public static readonly string[] All = { Admin, Accountant, Broker };

    /// <summary>The name shown on screen. Brokers are called "Agent"; the stored role, tables and addresses keep "Broker".</summary>
    public static string Label(string role) => role == Broker ? "Agent" : role;
}
