namespace carolijaAPI.Models;

public static class OrderStatuses
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Shipped = "Shipped";
    public const string Delivered = "Delivered";
    public const string Canceled = "Canceled";

    public static readonly string[] All = [Pending, Approved, Shipped, Delivered, Canceled];

    /// <summary>Statusi koji se racunaju kao ostvaren prihod.</summary>
    public static readonly string[] Revenue = [Approved, Shipped, Delivered];
}
