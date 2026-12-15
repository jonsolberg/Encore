using System;
using System.Drawing;
using System.Windows;
using WF = System.Windows.Forms;

namespace Encore;

/// <summary>Notification-area icon with a quick menu.</summary>
public sealed class TrayIcon : IDisposable
{
    readonly WF.NotifyIcon _icon;
    Action? _balloonClick;

    public TrayIcon()
    {
        var res = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/encore.ico"));
        _icon = new WF.NotifyIcon
        {
            Icon = res != null ? new Icon(res.Stream) : SystemIcons.Application,
            Text = "Encore",
            Visible = true,
            ContextMenuStrip = new WF.ContextMenuStrip(),
        };
        _icon.ContextMenuStrip.Opening += (_, _) => BuildMenu();
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == WF.MouseButtons.Left) App.Settings.OverlayVisible = !App.Settings.OverlayVisible;
        };
        _icon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == WF.MouseButtons.Left) App.Instance.OpenSettings();
        };
        _icon.BalloonTipClicked += (_, _) => _balloonClick?.Invoke();
        BuildMenu();
    }

    void BuildMenu()
    {
        var m = _icon.ContextMenuStrip!;
        m.Items.Clear();
        var s = App.Settings;

        var title = new WF.ToolStripMenuItem($"Encore {Updater.CurrentText}") { Enabled = false };
        m.Items.Add(title);
        m.Items.Add(new WF.ToolStripSeparator());

        m.Items.Add(Loc.T("PlayPause"), null, (_, _) => App.Media.PlayPause());
        m.Items.Add(Loc.T("Previous"), null, (_, _) => App.Media.Previous());
        m.Items.Add(Loc.T("Next"), null, (_, _) => App.Media.Next());
        m.Items.Add(Loc.T("Stop"), null, (_, _) => App.Media.Stop());
        m.Items.Add(new WF.ToolStripSeparator());

        m.Items.Add(Loc.T(s.OverlayVisible ? "HideOverlay" : "ShowOverlay"), null,
            (_, _) => s.OverlayVisible = !s.OverlayVisible);

        var pos = new WF.ToolStripMenuItem(Loc.T("Position"));
        foreach (var c in new[] { Corner.TopLeft, Corner.TopRight, Corner.BottomLeft, Corner.BottomRight })
        {
            var corner = c;
            pos.DropDownItems.Add(new WF.ToolStripMenuItem(Loc.T(c.ToString()), null, (_, _) => s.Corner = corner)
            {
                Checked = s.Corner == c,
            });
        }
        m.Items.Add(pos);

        m.Items.Add(new WF.ToolStripMenuItem(Loc.T("ClickThroughShort"), null, (_, _) => s.ClickThrough = !s.ClickThrough)
        {
            Checked = s.ClickThrough,
        });
        m.Items.Add(new WF.ToolStripSeparator());
        m.Items.Add(Loc.T("Settings"), null, (_, _) => App.Instance.OpenSettings());
        m.Items.Add(Loc.T("CheckNow"), null, (_, _) => App.Instance.OpenSettings(about: true, checkNow: true));
        m.Items.Add(Loc.T("About"), null, (_, _) => App.Instance.OpenSettings(about: true));
        m.Items.Add(new WF.ToolStripSeparator());
        m.Items.Add(Loc.T("Exit"), null, (_, _) => App.Instance.Quit());
        MenuRenderer.Apply(m, Theme.IsDark);
    }

    public void SetTooltip(string text)
    {
        // NotifyIcon.Text is limited to 127 characters.
        _icon.Text = text.Length > 120 ? text[..117] + "…" : text;
    }

    public void Balloon(string title, string text, Action? onClick = null)
    {
        _balloonClick = onClick;
        _icon.ShowBalloonTip(6000, title, text, WF.ToolTipIcon.None);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
