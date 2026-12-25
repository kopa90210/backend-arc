// // Myshop.Api/Services/OrderEmailService.cs
// // Lives in Myshop.Api because it uses MailKit (infrastructure concern)
// // but implements an interface from Myshop.Application (clean architecture)

// using MailKit.Net.Smtp;
// using MailKit.Security;
// using MimeKit;
// using Microsoft.Extensions.Options;
// using Myshop.Application.Interfaces;
// using Myshop.Application.Dtos;

// namespace Myshop.Api.Services
// {
//     public class OrderEmailService : IOrderEmailService
//     {
//         private readonly EmailSettings _settings;
//         private readonly ILogger<OrderEmailService> _logger;

//         public OrderEmailService(IOptions<EmailSettings> settings, ILogger<OrderEmailService> logger)
//         {
//             _settings = settings.Value;
//             _logger = logger;
//         }

//         public async Task SendNewOrderEmailAsync(OrderEmailDto dto)
//         {
//             try
//             {
//                 var message = new MimeMessage();
//                 message.From.Add(new MailboxAddress(_settings.FromName, _settings.FromEmail));
//                 message.To.Add(new MailboxAddress(dto.VendorName, dto.ToEmail));
//                 message.Subject = $"🛍️ New Order #{dto.OrderId} — {dto.Total:F2} EGP";

//                 message.Body = new TextPart("html")
//                 {
//                     Text = BuildEmailHtml(dto)
//                 };

//                 using var client = new SmtpClient();
//                 await client.ConnectAsync(_settings.Host, _settings.Port, SecureSocketOptions.StartTls);
//                 await client.AuthenticateAsync(_settings.Username, _settings.Password);
//                 await client.SendAsync(message);
//                 await client.DisconnectAsync(true);

//                 _logger.LogInformation("Order email sent to vendor {Email} for order #{OrderId}", dto.ToEmail, dto.OrderId);
//             }
//             catch (Exception ex)
//             {
//                 // Never crash the order flow because of email failure
//                 _logger.LogError(ex, "Failed to send order email to {Email} for order #{OrderId}", dto.ToEmail, dto.OrderId);
//             }
//         }

//         private static string BuildEmailHtml(OrderEmailDto dto)
//         {
//             // Build the items rows
//             var itemRows = string.Join("", dto.Items.Select(i => $"""
//                 <tr>
//                     <td style="padding:10px 12px;border-bottom:1px solid #f0e1d2;color:#1d130e;">{i.ProductName}</td>
//                     <td style="padding:10px 12px;border-bottom:1px solid #f0e1d2;text-align:center;color:#1d130e;">x{i.Quantity}</td>
//                     <td style="padding:10px 12px;border-bottom:1px solid #f0e1d2;text-align:right;color:#1d130e;">{i.Price * i.Quantity:F2} EGP</td>
//                 </tr>
//             """));

//             return $"""
//             <!DOCTYPE html>
//             <html>
//             <head><meta charset="UTF-8"></head>
//             <body style="margin:0;padding:0;background:#f5ede3;font-family:'Segoe UI',sans-serif;">

//               <table width="100%" cellpadding="0" cellspacing="0" style="background:#f5ede3;padding:32px 0;">
//                 <tr><td align="center">
//                   <table width="600" cellpadding="0" cellspacing="0" style="background:#ffffff;border-radius:16px;overflow:hidden;box-shadow:0 8px 24px rgba(28,16,8,0.10);">

//                     <!-- Header -->
//                     <tr>
//                       <td style="background:#2b1a12;padding:28px 32px;">
//                         <p style="margin:0;color:#f0d9c0;font-size:12px;text-transform:uppercase;letter-spacing:1.5px;">Myshop Platform</p>
//                         <h1 style="margin:8px 0 0;color:#ffffff;font-size:24px;font-weight:700;">New order received</h1>
//                       </td>
//                     </tr>

//                     <!-- Greeting -->
//                     <tr>
//                       <td style="padding:28px 32px 0;">
//                         <p style="margin:0;color:#1d130e;font-size:16px;">
//                           Hi <strong>{dto.VendorName}</strong>,
//                         </p>
//                         <p style="margin:10px 0 0;color:#5c4638;font-size:15px;line-height:1.6;">
//                           You have a new order on your store. Please log in to your dashboard and start processing it as soon as possible.
//                         </p>
//                       </td>
//                     </tr>

//                     <!-- Order summary card -->
//                     <tr>
//                       <td style="padding:24px 32px;">
//                         <table width="100%" cellpadding="0" cellspacing="0" style="background:#fff8ef;border-radius:12px;border:1px solid #f0e1d2;">
//                           <tr>
//                             <td style="padding:16px 20px;border-bottom:1px solid #f0e1d2;">
//                               <span style="color:#7a5a46;font-size:12px;text-transform:uppercase;letter-spacing:1px;">Order ID</span>
//                               <span style="float:right;font-weight:700;color:#1d130e;">#{dto.OrderId}</span>
//                             </td>
//                           </tr>
//                           <tr>
//                             <td style="padding:16px 20px;border-bottom:1px solid #f0e1d2;">
//                               <span style="color:#7a5a46;font-size:12px;text-transform:uppercase;letter-spacing:1px;">Date</span>
//                               <span style="float:right;font-weight:700;color:#1d130e;">{dto.CreatedAt:dd MMM yyyy, HH:mm} UTC</span>
//                             </td>
//                           </tr>
//                           <tr>
//                             <td style="padding:16px 20px;border-bottom:1px solid #f0e1d2;">
//                               <span style="color:#7a5a46;font-size:12px;text-transform:uppercase;letter-spacing:1px;">Items</span>
//                               <span style="float:right;font-weight:700;color:#1d130e;">{dto.ItemCount}</span>
//                             </td>
//                           </tr>
//                           <tr>
//                             <td style="padding:16px 20px;">
//                               <span style="color:#7a5a46;font-size:12px;text-transform:uppercase;letter-spacing:1px;">Total</span>
//                               <span style="float:right;font-weight:800;font-size:18px;color:#2b1a12;">{dto.Total:F2} EGP</span>
//                             </td>
//                           </tr>
//                         </table>
//                       </td>
//                     </tr>

//                     <!-- Items table -->
//                     <tr>
//                       <td style="padding:0 32px 24px;">
//                         <p style="margin:0 0 12px;font-weight:700;color:#1d130e;font-size:15px;">Order items</p>
//                         <table width="100%" cellpadding="0" cellspacing="0" style="border-radius:10px;overflow:hidden;border:1px solid #f0e1d2;">
//                           <thead>
//                             <tr style="background:#2b1a12;">
//                               <th style="padding:10px 12px;text-align:left;color:#f0d9c0;font-size:12px;font-weight:600;text-transform:uppercase;letter-spacing:0.8px;">Product</th>
//                               <th style="padding:10px 12px;text-align:center;color:#f0d9c0;font-size:12px;font-weight:600;text-transform:uppercase;letter-spacing:0.8px;">Qty</th>
//                               <th style="padding:10px 12px;text-align:right;color:#f0d9c0;font-size:12px;font-weight:600;text-transform:uppercase;letter-spacing:0.8px;">Subtotal</th>
//                             </tr>
//                           </thead>
//                           <tbody>
//                             {itemRows}
//                           </tbody>
//                         </table>
//                       </td>
//                     </tr>

//                     <!-- CTA button -->
//                     <tr>
//                       <td style="padding:0 32px 32px;text-align:center;">
//                         <a href="https://myshop.com/vendors/orders"
//                            style="display:inline-block;background:#2b1a12;color:#ffffff;text-decoration:none;padding:14px 32px;border-radius:10px;font-weight:700;font-size:15px;">
//                           View order in dashboard
//                         </a>
//                       </td>
//                     </tr>

//                     <!-- Footer -->
//                     <tr>
//                       <td style="background:#fdf6ec;padding:20px 32px;border-top:1px solid #f0e1d2;text-align:center;">
//                         <p style="margin:0;color:#7a5a46;font-size:12px;">
//                           This email was sent by Myshop Platform. Do not reply to this email.
//                         </p>
//                       </td>
//                     </tr>

//                   </table>
//                 </td></tr>
//               </table>

//             </body>
//             </html>
//             """;
//         }
//     }
// }