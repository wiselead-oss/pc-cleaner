using PcCleaner.Presentation.ViewModels;

namespace PcCleaner.App.Pages;

public partial class StoragePage : ContentPage
{
    public StoragePage(StorageViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
