using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace TMP.Work.CommunicatorPSDTU.UI.Wpf
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private const double CheckContentExtraWidth = 610d;

        private const double CheckContentExtraHeight = 200d;

        private double previousWidth, previousHeight;

        private bool isExpandedForCheckContent;

        public MainWindow() => this.InitializeComponent();

        private void OnNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
                e.Handled = true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to open '{e.Uri}': {ex.Message}");
            }
        }

        private void TabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (sender is not TabControl tabControl
                || tabControl.Name != "MainTabs"
                || e.OriginalSource is not TabControl)
            {
                return;
            }

            string? tag = (tabControl.SelectedItem as TabItem)?.Tag?.ToString();
            bool shouldExpand = string.Equals(tag, "CheckContent", StringComparison.Ordinal);

            if (shouldExpand == this.isExpandedForCheckContent)
            {
                return;
            }

            this.isExpandedForCheckContent = shouldExpand;

            if (shouldExpand)
            {
                this.ExpandForCheckContent();
            }
            else
            {
                this.RestoreSizeAfterCheckContent();
            }
        }

        private void ExpandForCheckContent()
        {
            // В развёрнутом окне размеры не меняем: пользователь сам управляет окном.
            if (this.WindowState == WindowState.Maximized)
            {
                return;
            }

            this.previousWidth = this.Width;
            this.previousHeight = this.Height;

            this.Width = Math.Max(this.MinWidth, this.Width + CheckContentExtraWidth);
            this.Height = Math.Max(this.MinHeight, this.Height + CheckContentExtraHeight);

            Rect workArea = SystemParameters.WorkArea;

            if (this.Left + this.Width > workArea.Right)
            {
                this.Left = Math.Max(workArea.Left, workArea.Right - this.Width);
            }

            if (this.Top + this.Height > workArea.Bottom)
            {
                this.Top = Math.Max(workArea.Top, workArea.Bottom - this.Height);
            }
        }

        private void RestoreSizeAfterCheckContent()
        {
            if (this.WindowState == WindowState.Maximized)
            {
                return;
            }

            if (this.previousWidth > 0 && this.previousHeight > 0)
            {
                this.Width = this.previousWidth;
                this.Height = this.previousHeight;
            }

            this.previousWidth = 0;
            this.previousHeight = 0;
        }
    }
}
