using Microsoft.Extensions.DependencyInjection;
using Parking.Application.ServiceContracts;
using Parking.WinForms.Bootstrap;

namespace Parking.WinForms.GateUI;

/// <summary>Hộp thoại đăng nhập trước khi mở FrmMain; gọi IAuthService.LoginAsync.</summary>
public sealed class FrmLogin : Form
{
    private static readonly Font LogoFont = new("Segoe UI", 28F, FontStyle.Bold);
    private static readonly Font BrandFont = new("Segoe UI", 15F, FontStyle.Bold);
    private static readonly Font BrandSubFont = new("Segoe UI", 10.5F);

    private readonly IServiceProvider _services;
    private readonly TextBox _txtUsername = new() { PlaceholderText = "Tên đăng nhập" };
    private readonly TextBox _txtPassword = new() { PlaceholderText = "Mật khẩu", UseSystemPasswordChar = true };
    private Button _btnLogin = null!;

    public FrmLogin(IServiceProvider services)
    {
        _services = services;
        InitializeComponent();
    }

    private void InitializeComponent()
    {
        Text = "Đăng nhập — Hệ thống quản lý bãi đỗ xe";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(780, 440);
        Font = Theme.Base;
        BackColor = Theme.Surface;

        // ----- Bên trái: khối nhận diện -----
        var brand = new Panel { Dock = DockStyle.Left, Width = 330, BackColor = Theme.PrimaryDark };
        brand.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            // Biểu tượng chữ "P" trong ô vuông bo góc
            var box = new Rectangle(40, 60, 64, 64);
            using (var path = RoundedRect(box, 14))
            using (var fill = new SolidBrush(Theme.Primary))
                g.FillPath(fill, path);
            TextRenderer.DrawText(g, "P", LogoFont, box, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            TextRenderer.DrawText(g, "HỆ THỐNG QUẢN LÝ", BrandFont, new Point(38, 145), Color.White, TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, "BÃI GIỮ XE", BrandFont, new Point(38, 178), Color.White, TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, "Đại học Bách khoa Hà Nội", BrandSubFont,
                new Point(40, 222), Theme.PrimaryLight, TextFormatFlags.NoPrefix);

            var bullets = new[] { "Vận hành cổng vào / ra", "Thẻ thành viên & ví trả trước", "Biểu phí, vi phạm & báo cáo" };
            for (int i = 0; i < bullets.Length; i++)
            {
                int y = 285 + i * 30;
                using var dot = new SolidBrush(Color.FromArgb(96, 165, 250));
                g.FillEllipse(dot, 42, y + 6, 8, 8);
                TextRenderer.DrawText(g, bullets[i], Theme.Base, new Point(60, y), Color.FromArgb(203, 213, 225), TextFormatFlags.NoPrefix);
            }
        };

        // ----- Bên phải: biểu mẫu -----
        var title = new Label
        {
            Text = "Đăng nhập",
            Font = new Font("Segoe UI", 20F, FontStyle.Bold),
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(50, 50)
        };
        var subtitle = new Label
        {
            Text = "Dành cho Quản lý bãi xe và Nhân viên trực cổng",
            ForeColor = Theme.Muted,
            AutoSize = true,
            Location = new Point(52, 96)
        };

        var lblUser = FieldLabel("Tài khoản", 140);
        StyleInput(_txtUsername, 164);
        var lblPass = FieldLabel("Mật khẩu", 214);
        StyleInput(_txtPassword, 238);

        _btnLogin = UiKit.MakeButton("Đăng nhập", async (_, _) => await LoginAsync());
        _btnLogin.AutoSize = false;
        _btnLogin.Bounds = new Rectangle(52, 296, 340, 42);

        var btnCancel = UiKit.MakeButton("Thoát", (_, _) => { DialogResult = DialogResult.Cancel; Close(); },
            ButtonKind.Secondary);
        btnCancel.AutoSize = false;
        btnCancel.Bounds = new Rectangle(52, 346, 340, 36);

        var hint = new Label
        {
            Text = "Demo: admin / Admin@123  ·  truccong1 / Gate@123",
            ForeColor = Theme.Muted,
            Font = new Font("Segoe UI", 8.5F),
            AutoSize = true,
            Location = new Point(52, 400)
        };

        var form = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
        form.Controls.AddRange(new Control[] { title, subtitle, lblUser, _txtUsername, lblPass, _txtPassword, _btnLogin, btnCancel, hint });

        Controls.Add(form);
        Controls.Add(brand);
        AcceptButton = _btnLogin;
        CancelButton = btnCancel;
        Shown += (_, _) => _txtUsername.Focus();
    }

    private static Label FieldLabel(string text, int y) => new()
    {
        Text = text,
        Font = Theme.Bold,
        ForeColor = Theme.Text,
        AutoSize = true,
        Location = new Point(52, y)
    };

    private static void StyleInput(TextBox tb, int y)
    {
        tb.BorderStyle = BorderStyle.FixedSingle;
        tb.Font = new Font("Segoe UI", 11.5F);
        tb.Bounds = new Rectangle(52, y, 340, 32);
    }

    private static System.Drawing.Drawing2D.GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        int d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private async Task LoginAsync()
    {
        _btnLogin.Enabled = false;
        await UiKit.SafeRunAsync(this, async () =>
        {
            using var scope = _services.CreateScope();
            var auth = scope.ServiceProvider.GetRequiredService<IAuthService>();
            await auth.LoginAsync(_txtUsername.Text, _txtPassword.Text);
            DialogResult = DialogResult.OK; // đóng hộp thoại
        });
        if (!IsDisposed)
            _btnLogin.Enabled = true;
    }
}
