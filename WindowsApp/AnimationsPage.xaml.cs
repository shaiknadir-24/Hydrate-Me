using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace HydrateMe.Desktop
{
    public sealed partial class AnimationsPage : Page
    {
        public AnimationsPage()
        {
            this.InitializeComponent();

            // This displays your currently active video when you open the page!
            SelectedText.Text = $"Currently Selected: {MainWindow.SelectedVideo}";
        }

        private void BoyButton_Click(object sender, RoutedEventArgs e)
        {
            MainWindow.SelectedVideo = "boyAnimation.mp4";
            SelectedText.Text = "Currently Selected: boyAnimation.mp4";
        }

        private void FemaleButton_Click(object sender, RoutedEventArgs e)
        {
            MainWindow.SelectedVideo = "FemailAnimation.mp4";
            SelectedText.Text = "Currently Selected: FemailAnimation.mp4";
        }

        private void MaleButton_Click(object sender, RoutedEventArgs e)
        {
            MainWindow.SelectedVideo = "MaleAnimation.mp4";
            SelectedText.Text = "Currently Selected: MaleAnimation.mp4";
        }

        private void CyclingButton_Click(object sender, RoutedEventArgs e)
        {
            MainWindow.SelectedVideo = "BoyCyclingAnimation.mp4";
            SelectedText.Text = "Currently Selected: BoyCyclingAnimation.mp4";
        }
    }
}
