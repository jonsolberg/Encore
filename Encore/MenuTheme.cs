using System.Drawing;
using System.Windows.Forms;

namespace Encore;

/// <summary>Dark/light colours for the tray menu (WinForms ContextMenuStrip).</summary>
sealed class MenuColors : ProfessionalColorTable
{
    readonly bool _dark;
    public MenuColors(bool dark) { _dark = dark; UseSystemColors = false; }

    public Color Back => _dark ? Color.FromArgb(0x2B, 0x2B, 0x2B) : Color.FromArgb(0xF9, 0xF9, 0xF9);
    public Color Fore => _dark ? Color.FromArgb(0xF2, 0xF2, 0xF2) : Color.FromArgb(0x1A, 0x1A, 0x1A);
    public Color Dim => _dark ? Color.FromArgb(0x8A, 0x8A, 0x8A) : Color.FromArgb(0x8A, 0x8A, 0x8A);
    public Color HoverColor => Hover;
    Color Hover => _dark ? Color.FromArgb(0x3D, 0x3D, 0x3D) : Color.FromArgb(0xE8, 0xE8, 0xEC);
    Color Line => _dark ? Color.FromArgb(0x45, 0x45, 0x45) : Color.FromArgb(0xDD, 0xDD, 0xE0);

    public override Color ToolStripDropDownBackground => Back;
    public override Color ImageMarginGradientBegin => Back;
    public override Color ImageMarginGradientMiddle => Back;
    public override Color ImageMarginGradientEnd => Back;
    public override Color MenuBorder => Line;
    public override Color MenuItemBorder => Hover;
    public override Color MenuItemSelected => Hover;
    public override Color MenuItemSelectedGradientBegin => Hover;
    public override Color MenuItemSelectedGradientEnd => Hover;
    public override Color MenuItemPressedGradientBegin => Hover;
    public override Color MenuItemPressedGradientEnd => Hover;
    public override Color SeparatorDark => Line;
    public override Color SeparatorLight => Line;
    public override Color CheckBackground => Back;
    public override Color CheckSelectedBackground => Hover;
    public override Color CheckPressedBackground => Hover;
}

sealed class MenuRenderer : ToolStripProfessionalRenderer
{
    readonly MenuColors _c;

    public MenuRenderer(bool dark) : base(new MenuColors(dark))
    {
        _c = (MenuColors)ColorTable;
        RoundedEdges = true;
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? _c.Fore : _c.Dim;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Enabled || !(e.Item.Selected || e.Item.Pressed)) return;
        var r = new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);
        using var b = new SolidBrush(_c.HoverColor);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var path = Rounded(r, 4);
        e.Graphics.FillPath(b, path);
    }

    static System.Drawing.Drawing2D.GraphicsPath Rounded(Rectangle r, int radius)
    {
        var p = new System.Drawing.Drawing2D.GraphicsPath();
        int d = radius * 2;
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = _c.Fore;
        base.OnRenderArrow(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var r = e.ImageRectangle;
        using var font = new Font("Segoe MDL2 Assets", 10f);
        TextRenderer.DrawText(e.Graphics, "", font, r, _c.Fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        var b = e.Item.Bounds;
        int y = b.Height / 2;
        using var pen = new Pen(_c.SeparatorDark);
        e.Graphics.DrawLine(pen, 28, y, b.Width - 4, y);
    }

    public static void Apply(ToolStrip strip, bool dark)
    {
        var r = new MenuRenderer(dark);
        strip.Renderer = r;
        strip.BackColor = ((MenuColors)r.ColorTable).Back;
        strip.ForeColor = ((MenuColors)r.ColorTable).Fore;
        foreach (ToolStripItem item in strip.Items)
            if (item is ToolStripMenuItem mi && mi.HasDropDownItems)
                Apply(mi.DropDown, dark);
    }
}
