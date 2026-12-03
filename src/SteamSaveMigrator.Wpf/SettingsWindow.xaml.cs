using System.Windows;

namespace SteamSaveMigrator.Wpf;

public partial class SettingsWindow : Window
{
    public SettingsWindow(int initialTabIndex = 0)
    {
        InitializeComponent();

        if (initialTabIndex >= 0 && initialTabIndex < SettingsTabs.Items.Count)
        {
            SettingsTabs.SelectedIndex = initialTabIndex;
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
