using System.Globalization;
using System.Net;
using carolijaAPI.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace carolijaAPI.Services
{
    /// <summary>Sastavlja emailove o narudžbama: nova narudžba (admin + kupac) i promjena statusa (kupac).</summary>
    public class OrderNotificationService
    {
        private static readonly CultureInfo Bs = CultureInfo.GetCultureInfo("bs-Latn-BA");

        private readonly AppDbContext _context;
        private readonly EmailQueue _queue;
        private readonly EmailOptions _options;
        private readonly string[] _adminRecipients;

        public OrderNotificationService(AppDbContext context, EmailQueue queue, IOptions<EmailOptions> options, IConfiguration configuration)
        {
            _context = context;
            _queue = queue;
            _options = options.Value;
            _adminRecipients = _options.AdminRecipients.Length > 0
                ? _options.AdminRecipients
                : configuration.GetSection("Seed:AdminEmails").Get<string[]>() ?? [];
        }

        public async Task OrderPlacedAsync(int orderId, CancellationToken ct = default)
        {
            if (!_options.IsConfigured) return;
            var data = await LoadAsync(orderId, ct);
            if (data is null) return;
            var (order, email) = data.Value;

            if (_adminRecipients.Length > 0)
            {
                var body = Layout($"Nova narudžba #{order.OrderID}",
                    $"<p><strong>{E(order.CustomerName)}</strong> je upravo naručio/la {order.OrderItems.Sum(i => i.Quantity)} kom. u vrijednosti <strong>{Money(order.TotalAmount)}</strong>.</p>"
                    + ItemsTable(order) + CustomerBlock(order, email)
                    + Button($"{_options.SiteUrl}/admin/orders?status={OrderStatuses.Pending}", "Otvori narudžbe"));
                _queue.TryEnqueue(new EmailMessage(_adminRecipients, $"🌿 Nova narudžba #{order.OrderID} — {Money(order.TotalAmount)}", body, email));
            }

            if (!string.IsNullOrWhiteSpace(email))
            {
                var body = Layout("Hvala na narudžbi!",
                    $"<p>Pozdrav {E(FirstName(order.CustomerName))},</p><p>primili smo vašu narudžbu <strong>#{order.OrderID}</strong>. Javit ćemo vam se čim je pregledamo i pripremimo biljke.</p>"
                    + ItemsTable(order) + CustomerBlock(order, null)
                    + Button($"{_options.SiteUrl}/orders", "Pogledaj narudžbu"));
                _queue.TryEnqueue(new EmailMessage([email], $"Narudžba #{order.OrderID} je primljena", body));
            }
        }

        public async Task StatusChangedAsync(int orderId, CancellationToken ct = default)
        {
            if (!_options.IsConfigured) return;
            var data = await LoadAsync(orderId, ct);
            if (data is null || string.IsNullOrWhiteSpace(data.Value.Email)) return;
            var (order, email) = data.Value;

            var (subject, text) = order.Status switch
            {
                OrderStatuses.Approved => ("je potvrđena", "Vaša narudžba je potvrđena i biljke se pripremaju za slanje."),
                OrderStatuses.Shipped => ("je poslana", "Vaša narudžba je poslana. Uskoro stiže na vašu adresu!"),
                OrderStatuses.Delivered => ("je isporučena", "Narudžba je isporučena. Uživajte u novim biljkama! 🌱"),
                OrderStatuses.Canceled => ("je otkazana", "Vaša narudžba je otkazana. Ako je ovo greška, slobodno nam se javite."),
                _ => (null, null)
            };
            if (subject is null) return;

            var body = Layout($"Narudžba #{order.OrderID} {subject}",
                $"<p>Pozdrav {E(FirstName(order.CustomerName))},</p><p>{text}</p>" + ItemsTable(order)
                + Button($"{_options.SiteUrl}/orders", "Moje narudžbe"));
            _queue.TryEnqueue(new EmailMessage([email!], $"Narudžba #{order.OrderID} {subject}", body));
        }

        public async Task CanceledByCustomerAsync(int orderId, CancellationToken ct = default)
        {
            if (!_options.IsConfigured || _adminRecipients.Length == 0) return;
            var data = await LoadAsync(orderId, ct);
            if (data is null) return;
            var (order, email) = data.Value;
            var body = Layout($"Kupac je otkazao narudžbu #{order.OrderID}",
                $"<p><strong>{E(order.CustomerName)}</strong> je otkazao/la narudžbu od {Money(order.TotalAmount)}. Biljke su vraćene na stanje.</p>" + ItemsTable(order));
            _queue.TryEnqueue(new EmailMessage(_adminRecipients, $"Otkazana narudžba #{order.OrderID}", body, email));
        }

        private async Task<(Order Order, string? Email)?> LoadAsync(int orderId, CancellationToken ct)
        {
            var order = await _context.Orders.AsNoTracking().Include(o => o.OrderItems).FirstOrDefaultAsync(o => o.OrderID == orderId, ct);
            if (order is null) return null;
            var email = await _context.Users.Where(u => u.Id == order.UserID).Select(u => u.Email).FirstOrDefaultAsync(ct);
            return (order, email);
        }

        public static string ItemsTable(Order order)
        {
            var rows = string.Concat(order.OrderItems.Select(i =>
                $"<tr><td style=\"padding:8px 0;border-bottom:1px solid #eee\">{E(i.ProductName)}{(string.IsNullOrEmpty(i.VariantName) ? "" : $" <span style=\"color:#6b7d72\">({E(i.VariantName)})</span>")}</td>"
                + $"<td style=\"padding:8px 0;border-bottom:1px solid #eee;text-align:center\">{i.Quantity}×</td>"
                + $"<td style=\"padding:8px 0;border-bottom:1px solid #eee;text-align:right\">{Money(i.Quantity * i.PriceAtPurchase)}</td></tr>"));
            return $"<table style=\"width:100%;border-collapse:collapse;margin:16px 0\">{rows}"
                 + $"<tr><td colspan=\"2\" style=\"padding:10px 0;font-weight:700\">Ukupno</td><td style=\"padding:10px 0;text-align:right;font-weight:700\">{Money(order.TotalAmount)}</td></tr></table>";
        }

        private static string CustomerBlock(Order order, string? email)
        {
            var address = string.Join(", ", new[] { order.Address, $"{order.PostalCode} {order.City}".Trim() }.Where(s => !string.IsNullOrWhiteSpace(s)));
            return "<div style=\"background:#f4f1e8;border-radius:12px;padding:12px 16px;margin:12px 0;font-size:14px;line-height:1.6\">"
                + $"<strong>Dostava:</strong> {E(order.CustomerName)}<br>{E(address)}<br>Telefon: {E(order.Phone)}"
                + (string.IsNullOrWhiteSpace(email) ? "" : $"<br>Email: {E(email)}")
                + (string.IsNullOrWhiteSpace(order.Note) ? "" : $"<br><em>Napomena: {E(order.Note)}</em>")
                + "</div>";
        }

        private static string Layout(string title, string content) =>
            "<div style=\"font-family:Segoe UI,Arial,sans-serif;max-width:560px;margin:0 auto;color:#1f2d24\">"
            + "<div style=\"background:#1d4a32;color:#fff;padding:18px 24px;border-radius:14px 14px 0 0;font-size:20px;font-weight:700\">🌿 Čarolija</div>"
            + $"<div style=\"border:1px solid #e5e2d8;border-top:0;border-radius:0 0 14px 14px;padding:20px 24px\"><h2 style=\"margin:0 0 12px;font-size:20px\">{E(title)}</h2>{content}</div>"
            + "<p style=\"color:#8a978f;font-size:12px;text-align:center\">Biljke iz našeg plastenika</p></div>";

        private static string Button(string url, string text) =>
            $"<p style=\"margin:20px 0 4px\"><a href=\"{E(url)}\" style=\"background:#1d4a32;color:#fff;padding:10px 18px;border-radius:999px;text-decoration:none;font-weight:600\">{E(text)}</a></p>";

        public static string Money(decimal amount) => amount.ToString("N2", Bs) + " KM";
        private static string FirstName(string name) => name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? name;
        private static string E(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);
    }
}
