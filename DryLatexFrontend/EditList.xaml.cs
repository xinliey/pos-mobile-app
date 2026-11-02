using System.Text.Json;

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
            HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

            var response = await client.GetAsync("http://192.168.1.181:5205/api/Print/GetBillList");

            string json = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                await DisplayAlert("Error", $"โหลดรายการบิลไม่ได้\nStatus: {response.StatusCode}", "OK");
                return;
            }

            bills = JsonSerializer.Deserialize<List<Bill>>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            BillCollection.ItemsSource = bills;
        }
        catch (Exception)
        {
            // keep showing the last list we had
            await DisplayAlert("Error", "เชื่อมต่อเซิร์ฟเวอร์ไม่ได้ กรุณาตรวจสอบ WiFi แล้วเปิดหน้านี้ใหม่", "OK");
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