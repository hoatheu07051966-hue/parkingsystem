using System.Diagnostics;
using System.Drawing.Drawing2D;
using Parking.Domain.Exceptions;

namespace Parking.WinForms.Bootstrap;

/// <summary>Cấu hình hiển thị đọc từ appsettings.json (danh sách bãi, bãi trực mặc định).</summary>
public sealed record ParkingUiOptions(IReadOnlyList<string> LotIds, string DefaultGateLotId);

/// <summary>Mục chọn trong ComboBox (hiển thị tiếng Việt, giữ giá trị gốc).</summary>
public sealed record Choice<T>(string Text, T Value)
{
    public override string ToString() => Text;
}

/// <summary>Kiểu nút: màu theo mức độ quan trọng của thao tác.</summary>
public enum ButtonKind { Primary, Success, Danger, Secondary }

/// <summary>Bảng màu và phông chữ dùng chung cho toàn bộ giao diện.</summary>
public static class Theme
{
    public static readonly Color Primary = Color.FromArgb(29, 78, 216);       // xanh đậm
    public static readonly Color PrimaryDark = Color.FromArgb(30, 58, 138);
    public static readonly Color PrimaryLight = Color.FromArgb(219, 234, 254);
    public static readonly Color Success = Color.FromArgb(22, 163, 74);
    public static readonly Color Warning = Color.FromArgb(217, 119, 6);
    public static readonly Color Danger = Color.FromArgb(220, 38, 38);
    public static readonly Color Background = Color.FromArgb(241, 245, 249);  // nền trang
    public static readonly Color Surface = Color.White;                       // nền thẻ (card)
    public static readonly Color Border = Color.FromArgb(226, 232, 240);
    public static readonly Color Text = Color.FromArgb(15, 23, 42);
    public static readonly Color Muted = Color.FromArgb(100, 116, 139);
    public static readonly Color HeaderRow = Color.FromArgb(241, 245, 249);
    public static readonly Color AltRow = Color.FromArgb(248, 250, 252);

    public static readonly Font Base = new("Segoe UI", 10F);
    public static readonly Font Bold = new("Segoe UI Semibold", 10F);
    public static readonly Font CardTitle = new("Segoe UI Semibold", 11F);
    public static readonly Font Mono = new("Consolas", 9.5F);

    public static Color Darken(Color c, float f = 0.12f)
        => Color.FromArgb(c.A, (int)(c.R * (1 - f)), (int)(c.G * (1 - f)), (int)(c.B * (1 - f)));
}

/// <summary>Tiện ích dựng giao diện bằng code và bắt lỗi tập trung (không lộ stack trace).</summary>
public static class UiKit
{
    /// <summary>Bắt lỗi tập trung cho mọi thao tác bấm nút.</summary>
    public static async Task SafeRunAsync(Control owner, Func<Task> action)
    {
        var oldCursor = owner.Cursor;
        try
        {
            owner.Cursor = Cursors.WaitCursor;
            await action();
        }
        catch (ParkingDomainException ex)
        {
            MessageBox.Show(owner, ex.Message, "Không thể thực hiện", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(owner, ex.Message, "Dữ liệu không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            Trace.WriteLine(ex);
            MessageBox.Show(owner, "Đã xảy ra lỗi hệ thống. Vui lòng thử lại hoặc liên hệ quản trị viên.",
                "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (!owner.IsDisposed)
                owner.Cursor = oldCursor;
        }
    }

    public static void Info(Control owner, string message)
        => MessageBox.Show(owner, message, "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);

    /// <summary>Bảng 2 cột: nhãn | ô nhập.</summary>
    public static TableLayoutPanel FormTable(int labelWidth = 140)
    {
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            Padding = new Padding(4)
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, labelWidth + 40)); // chừa chỗ cho nhãn dài, không xuống dòng
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        return table;
    }

    public static T Row<T>(TableLayoutPanel table, string label, T control) where T : Control
    {
        int row = table.RowCount;
        table.RowCount = row + 1;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(new Label
        {
            Text = label,
            AutoSize = true,
            UseMnemonic = false,
            Anchor = AnchorStyles.Left,
            ForeColor = Theme.Muted,
            Margin = new Padding(3, 9, 3, 3)
        }, 0, row);
        control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        control.Margin = new Padding(3, 4, 3, 4);
        table.Controls.Add(control, 1, row);
        return control;
    }

    /// <summary>Ô nhập kèm một nút nhỏ bên phải trên cùng một dòng (ví dụ ô ảnh + "Chọn ảnh…").</summary>
    public static TableLayoutPanel WithButton(Control input, Button button)
    {
        var row = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, Margin = Padding.Empty };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        input.Margin = new Padding(0, 4, 6, 0);
        button.Margin = Padding.Empty;
        row.Controls.Add(input, 0, 0);
        row.Controls.Add(button, 1, 0);
        return row;
    }

    public static FlowLayoutPanel Buttons(params Control[] controls)
    {
        var flow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0, 6, 0, 2)
        };
        flow.Controls.AddRange(controls);
        return flow;
    }

    /// <summary>Nút phẳng có màu theo <paramref name="kind"/>.</summary>
    public static Button MakeButton(string text, EventHandler onClick, ButtonKind kind = ButtonKind.Primary)
    {
        var btn = new Button
        {
            Text = text,
            AutoSize = true,
            MinimumSize = new Size(0, 36),
            Padding = new Padding(10, 2, 10, 2),
            Margin = new Padding(0, 0, 8, 6),
            FlatStyle = FlatStyle.Flat,
            Font = Theme.Bold,
            Cursor = Cursors.Hand,
            UseMnemonic = false, // hiện đúng ký tự "&" trong nhãn nút
            UseVisualStyleBackColor = false
        };
        StyleButton(btn, kind);
        btn.Click += onClick;
        return btn;
    }

    public static void StyleButton(Button btn, ButtonKind kind)
    {
        Color back = kind switch
        {
            ButtonKind.Success => Theme.Success,
            ButtonKind.Danger => Theme.Danger,
            ButtonKind.Secondary => Theme.Surface,
            _ => Theme.Primary
        };
        btn.BackColor = back;
        btn.ForeColor = kind == ButtonKind.Secondary ? Theme.Text : Color.White;
        btn.FlatAppearance.BorderSize = kind == ButtonKind.Secondary ? 1 : 0;
        btn.FlatAppearance.BorderColor = Theme.Border;
        btn.FlatAppearance.MouseOverBackColor = kind == ButtonKind.Secondary ? Theme.AltRow : Theme.Darken(back);
        btn.FlatAppearance.MouseDownBackColor = Theme.Darken(back, 0.22f);
    }

    /// <summary>Khối nội dung dạng thẻ (card): nền trắng, viền mảnh, tiêu đề có vạch màu nhấn.</summary>
    public static Panel Group(string title, Control content)
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(6), Padding = new Padding(14, 8, 14, 12) };

        var header = new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 34,
            Font = Theme.CardTitle,
            ForeColor = Theme.PrimaryDark,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 0, 0)
        };
        header.Paint += (_, e) =>
        {
            using var bar = new SolidBrush(Theme.Primary);
            e.Graphics.FillRectangle(bar, 0, 8, 4, header.Height - 16);
        };

        content.Dock = DockStyle.Fill;
        card.Controls.Add(content);
        card.Controls.Add(header);
        return card;
    }

    /// <summary>Panel cuộn dọc chứa các khối xếp chồng từ trên xuống.</summary>
    public static Panel Stack(params Control[] blocks)
    {
        var panel = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        // Dock=Top xếp ngược thứ tự thêm, nên thêm từ khối cuối lên khối đầu
        for (int i = blocks.Length - 1; i >= 0; i--)
        {
            blocks[i].Dock = DockStyle.Top;
            panel.Controls.Add(blocks[i]);
        }
        return panel;
    }

    public static DataGridView Grid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            RowHeadersVisible = false,
            BackgroundColor = Theme.Surface,
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            GridColor = Theme.Border,
            EnableHeadersVisualStyles = false,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 36,
            Font = Theme.Base
        };
        grid.RowTemplate.Height = 32;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.HeaderRow;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
        grid.ColumnHeadersDefaultCellStyle.Font = Theme.Bold;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.HeaderRow;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 0, 0);
        grid.DefaultCellStyle.ForeColor = Theme.Text;
        grid.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
        grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
        grid.DefaultCellStyle.Padding = new Padding(6, 0, 0, 0);
        grid.AlternatingRowsDefaultCellStyle.BackColor = Theme.AltRow;
        grid.DataBindingComplete += (s, _) => ApplyHeaders((DataGridView)s!);
        return grid;
    }

    /// <summary>Gán dữ liệu và đổi tiêu đề cột sang tiếng Việt: headers = ("TênThuộcTính", "Tiêu đề").</summary>
    public static void Bind<T>(DataGridView grid, IEnumerable<T> data, params (string Property, string Header)[] headers)
    {
        grid.Tag = headers;
        grid.DataSource = data.ToList();
        ApplyHeaders(grid);
    }

    private static void ApplyHeaders(DataGridView grid)
    {
        var headers = grid.Tag as (string Property, string Header)[];
        if (headers is null)
            return;
        foreach (var (property, header) in headers)
        {
            var col = grid.Columns[property];
            if (col is not null)
                col.HeaderText = header;
        }
    }

    public static string Money(long amount) => $"{amount:N0}đ";

    // ======================= Áp giao diện cho cả cây control =======================

    /// <summary>Đặt màu nền, phông, kiểu viền cho mọi control con (gọi một lần sau khi dựng form).</summary>
    public static void ApplyTheme(Control root)
    {
        foreach (Control c in root.Controls)
        {
            switch (c)
            {
                case CardPanel:
                    c.BackColor = Theme.Surface;
                    break;
                case TabControl tabs:
                    StyleTabs(tabs);
                    break;
                case TabPage page:
                    page.BackColor = Theme.Background;
                    page.UseVisualStyleBackColor = false;
                    break;
                case SplitContainer split:
                    split.BackColor = Theme.Background;
                    split.Panel1.BackColor = Theme.Background;
                    split.Panel2.BackColor = Theme.Background;
                    break;
                case TextBox tb:
                    tb.BorderStyle = BorderStyle.FixedSingle;
                    tb.Font = tb.Multiline ? Theme.Mono : Theme.Base;
                    if (tb.ReadOnly) tb.BackColor = Theme.Surface;
                    break;
                case ComboBox cb:
                    cb.Font = Theme.Base; // giữ kiểu chuẩn: kiểu Flat vẽ lỗi mũi tên khi đổi cỡ cửa sổ
                    break;
                case NumericUpDown num:
                    num.BorderStyle = BorderStyle.FixedSingle;
                    num.Font = Theme.Base;
                    break;
                case DateTimePicker dtp:
                    dtp.Font = Theme.Base;
                    break;
                case CheckBox chk:
                    chk.ForeColor = Theme.Text;
                    chk.BackColor = Color.Transparent;
                    break;
                case Label lbl:
                    lbl.BackColor = Color.Transparent;
                    break;
                case UserControl uc:
                    uc.BackColor = Theme.Background;
                    break;
                case TableLayoutPanel or FlowLayoutPanel:
                    c.BackColor = Color.Transparent;
                    break;
                case Panel p when p.Parent is CardPanel || IsInsideCard(p):
                    p.BackColor = Theme.Surface;
                    break;
            }

            if (c is not DataGridView)
                ApplyTheme(c);
        }
    }

    private static bool IsInsideCard(Control c)
    {
        for (var p = c.Parent; p is not null; p = p.Parent)
            if (p is CardPanel) return true;
        return false;
    }

    /// <summary>Tab phẳng: tab đang chọn nền trắng, chữ đậm và vạch màu nhấn bên dưới.</summary>
    private static void StyleTabs(TabControl tabs)
    {
        if (tabs.DrawMode == TabDrawMode.OwnerDrawFixed)
            return;
        tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
        tabs.SizeMode = TabSizeMode.Fixed;
        tabs.ItemSize = new Size(190, 38);
        tabs.Padding = new Point(16, 6);
        tabs.Font = Theme.Base;
        tabs.DrawItem += (_, e) =>
        {
            var page = tabs.TabPages[e.Index];
            bool selected = e.Index == tabs.SelectedIndex;
            var rect = e.Bounds;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var bg = new SolidBrush(selected ? Theme.Surface : Theme.Background))
                g.FillRectangle(bg, rect);
            if (selected)
            {
                using var accent = new SolidBrush(Theme.Primary);
                g.FillRectangle(accent, rect.Left, rect.Bottom - 3, rect.Width, 3);
            }
            TextRenderer.DrawText(g, page.Text, selected ? Theme.Bold : Theme.Base, rect,
                selected ? Theme.Primary : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };
    }
}

/// <summary>Panel nền trắng có viền mảnh — khung của mỗi khối chức năng.</summary>
public sealed class CardPanel : Panel
{
    public CardPanel()
    {
        BackColor = Theme.Surface;
        DoubleBuffered = true;
        ResizeRedraw = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}
