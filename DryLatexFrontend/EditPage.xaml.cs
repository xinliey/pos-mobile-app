using System.Text.Json;
using System.Text;
namespace DryLatexApp;

public partial class EditPage : ContentPage
{
	Bill bill;
    int id;
	public EditPage(Bill selectedBill)
	{
        
		InitializeComponent();
        bill = selectedBill;
        id = bill.Id;
        TestDisplay();
    }
    private async void TestDisplay()
    {
        //retreive data from database 
        NameInput.Text = bill.Name;
        WeightInput.Text = bill.TotalWeight;
        BucketInput.Text = bill.Bucket;
        DeductInput.Text = bill.Deduct;
        PriceInput.Text = bill.Price;
        TotalInput.Text = bill.Total;
        Dividened.SelectedItem = bill.Divide;
        
       
    }

    // lock all buttons while a request is running, so one tap = one save / one print / one delete
    private async Task RunLocked(Func<Task> action)
    {
        saveprintbtn.IsEnabled = false;
        saveeditbtn.IsEnabled = false;
        Deletebtn.IsEnabled = false;
        try
        {
            await action();
        }
        finally
        {
            saveprintbtn.IsEnabled = true;
            saveeditbtn.IsEnabled = true;
            Deletebtn.IsEnabled = true;
        }
    }

    private async void saveprintbtn_Clicked(object sender, EventArgs e) => await RunLocked(SaveAndPrint);

    private async void saveeditbtn_Clicked(object sender, EventArgs e) => await RunLocked(SaveEdit);

    private async void Deletebtn_Clicked(object sender, EventArgs e) => await RunLocked(DeleteBill);

    private async Task SaveAndPrint()
    {

        string name = NameInput.Text;
        string weightText = WeightInput.Text;
        string bucketText = BucketInput.Text;
        string deductText = DeductInput.Text;
        string priceText = PriceInput.Text;
        TotalInput.Text = "";
        string divideText = Dividened.SelectedItem.ToString();
        // Default name if empty
      

        if (string.IsNullOrWhiteSpace(bucketText))
        {
            bucketText = "0";

        }

        if (string.IsNullOrWhiteSpace(weightText))
        {
            await DisplayAlert("Error", "กรุณาใส่น้ำหนักให้ถูกต้อง", "OK");
            return;
        }

        // Validate deduct



        if (string.IsNullOrWhiteSpace(deductText))
        {
            await DisplayAlert("Error", "กรุณาใส่หักน้ำให้ถูกต้อง", "OK");
            return;
        }


        if (string.IsNullOrWhiteSpace(priceText))
        {
            await DisplayAlert("Error", "กรุณาใส่ราคาให้ถูกต้อง", "OK");
            return;
        }

        //after data confirmation 
        var data = new
        {
            Id = id,
            Name = name,
            Totalweight = weightText,
            Bucket = bucketText,
            Deduct = deductText,
            Price = priceText,
            Total = "",//recalculate in the backend
            Divide = divideText,
            Type = bill.Type
          
       
        };

        try
        {
            HttpClient client = new HttpClient();

            string json = JsonSerializer.Serialize(data);

            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await client.PostAsync(
                "http://192.168.1.181:5205/api/Print/EditDataAndPrint",
                content);

            string result = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {

                await DisplayAlert("Server Response","กำลังปริ้น", "OK");
                TotalInput.Text = result;
            }
            else
            {
                await DisplayAlert("Error", $"Status: {response.StatusCode}\n\n{result}", "OK");
            }
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error", ex.ToString(), "OK");
        }
    }

    private async Task SaveEdit()
    {
        string name = NameInput.Text;
        string weightText = WeightInput.Text;
        string bucketText = BucketInput.Text;
        string deductText = DeductInput.Text;
        string priceText = PriceInput.Text;
        TotalInput.Text = "";
        string divideText = Dividened.SelectedItem.ToString();
        // Default name if empty


        if (string.IsNullOrWhiteSpace(bucketText))
        {
            bucketText = "0";

        }
        if (string.IsNullOrWhiteSpace(divideText))
        {
            divideText = "???????";

        }

        if (string.IsNullOrWhiteSpace(weightText))
        {
            await DisplayAlert("Error", "กรุณาใส่น้ำหนักให้ถูกต้อง", "OK");
            return;
        }

        // Validate deduct



        if (string.IsNullOrWhiteSpace(deductText))
        {
            await DisplayAlert("Error", "กรุณาใส่หักน้ำให้ถูกต้อง", "OK");
            return;
        }


        if (string.IsNullOrWhiteSpace(priceText))
        {
            await DisplayAlert("Error", "กรุณาใส่ราคาห้ถูกต้อง", "OK");
            return;
        }

        //after data confirmation 
        var data = new
        {
            Id = id,
            Name = name,
            Totalweight = weightText,
            Bucket = bucketText,
            Deduct = deductText,
            Price = priceText,
            Total = "",//recalculate in the backend
            Divide= divideText,
                Type = bill.Type
        };

        try
        {
            HttpClient client = new HttpClient();

            string json = JsonSerializer.Serialize(data);

            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await client.PostAsync(
                "http://192.168.1.181:5205/api/Print/EditData",
                content);

            string result = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {

                await DisplayAlert("Server Response", "บันถึงสำเร็จ", "OK");
                TotalInput.Text = result;
            }
            else
            {
                await DisplayAlert("Error", $"Status: {response.StatusCode}\n\n{result}", "OK");
            }
        }
        catch (Exception ex)
        {
            await DisplayAlert("Error", ex.ToString(), "OK");
        }
    }

    private async Task DeleteBill()
    {
        try
        {
            HttpClient client = new HttpClient();
            var response = await client.DeleteAsync($"http://192.168.1.181:5205/api/Print/Delete/{bill.Id}");
            if (response.IsSuccessStatusCode)
            {

                await DisplayAlert("Server Response", "ลบบิลสำเร็จ", "OK");
                await Navigation.PopAsync();
            }

            else
            {
                await DisplayAlert("Error", $"Status: {response.StatusCode}\n\n", "OK");
            }

        }
        catch (Exception ex)
        {
            await DisplayAlert("Error", ex.ToString(), "OK");
        }
    }
}