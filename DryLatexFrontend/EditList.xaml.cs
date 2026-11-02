namespace DryLatexApp;

public partial class EditList : ContentPage
{
	List<Bill> bills;
	public EditList()
	{
		InitializeComponent();
        // bills are loaded in OnAppearing, which also runs the first time the page shows
	}
    protected override void OnAppearing()
    {
        base.OnAppearing();
        LoadBills();
    }
    private async void LoadBills()
    {
        // async void: any exception that escapes here closes the app, so catch everything
        try
        {
            bills = await Api.GetAsync<List<Bill>>("api/Print/GetBillList");
            BillCollection.ItemsSource = bills;
        }
        catch (Exception ex)
        {
            // keep showing the last list we had
            await ErrorDialog.ShowAsync(this, ex);
        }
    }
    private async void BillCollection_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selectedBill = e.CurrentSelection.FirstOrDefault() as Bill;

        if (selectedBill == null)
            return;

        await Navigation.PushAsync(new EditPage(selectedBill));
        BillCollection.SelectedItem = null; //reset the index so the same index can be selected 
    }
}