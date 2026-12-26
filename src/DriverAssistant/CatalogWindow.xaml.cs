namespace DriverAssistant;

public partial class CatalogWindow : Window
{
    public CatalogWindow() => InitializeComponent();
    private void FitGuide(object sender, SizeChangedEventArgs e)
    {
        SearchIcon.Visibility = e.NewSize.Height < 86 ? Visibility.Collapsed : Visibility.Visible;
    }
}
