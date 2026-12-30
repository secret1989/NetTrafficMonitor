using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using NetTrafficMonitor.Services;

namespace NetTrafficMonitor;

public enum ModernDialogKind
{
    Info,
    Question,
    Warning,
    Error
}

public partial class ModernDialogWindow : Window
{
    public ModernDialogWindow(string title, string message, ModernDialogKind kind, bool isConfirm)
    {
        InitializeComponent();

        bool isRtl = !LocalizationService.IsEnglish;
        RootCard.FlowDirection = isRtl ? System.Windows.FlowDirection.RightToLeft : System.Windows.FlowDirection.LeftToRight;
        IconBadge.Margin = isRtl ? new Thickness(0) : new Thickness(0, 0, 10, 0);
        TxtTitle.Margin = isRtl ? new Thickness(0, 0, 10, 0) : new Thickness(0);

        TxtTitle.Text = title;
        TxtMessage.Text = message;

        (string glyph, System.Windows.Media.Color bgTint, string accentKey) = kind switch
        {
            ModernDialogKind.Warning => ("⚠", System.Windows.Media.Color.FromArgb(42, 245, 158, 11), "AccentAmber"),
            ModernDialogKind.Error => ("✕", System.Windows.Media.Color.FromArgb(42, 239, 68, 68), "AccentRed"),
            ModernDialogKind.Question => ("🎮", System.Windows.Media.Color.FromArgb(42, 56, 189, 248), "AccentBlue"),
            _ => ("ℹ", System.Windows.Media.Color.FromArgb(42, 56, 189, 248), "AccentBlue")
        };

        TxtIcon.Text = glyph;
        IconBadge.Background = new SolidColorBrush(bgTint);
        TxtIcon.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, accentKey);

        if (isConfirm)
        {
            BtnCancel.Visibility = Visibility.Visible;
            BtnCancel.Content = LocalizationService.T("DialogNo");
            BtnOk.Content = LocalizationService.T("DialogYes");
            BtnOk.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, accentKey);
            BtnCancel.Margin = isRtl ? new Thickness(8, 0, 0, 0) : new Thickness(0, 0, 8, 0);
        }
        else
        {
            BtnCancel.Visibility = Visibility.Collapsed;
            BtnOk.Content = LocalizationService.T("DialogOk");
        }

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = false;
                Close();
            }
        };
    }

    public static bool ShowConfirm(Window? owner, string title, string message, ModernDialogKind kind = ModernDialogKind.Question)
    {
        var dlg = new ModernDialogWindow(title, message, kind, isConfirm: true);
        if (owner != null && owner.IsVisible) dlg.Owner = owner;
        return dlg.ShowDialog() == true;
    }

    public static void ShowInfo(Window? owner, string title, string message, ModernDialogKind kind = ModernDialogKind.Info)
    {
        var dlg = new ModernDialogWindow(title, message, kind, isConfirm: false);
        if (owner != null && owner.IsVisible) dlg.Owner = owner;
        dlg.ShowDialog();
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    private void BtnOk_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
