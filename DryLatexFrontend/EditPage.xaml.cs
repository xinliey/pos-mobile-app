namespace DryLatexApp;

public partial class EditPage : ContentPage
{
	Bill bill;
    int id;
	public EditPage(Bill selectedBill)
	{

		InitializeComponent();
        DryLatexTypePicker.ItemsSource = BillInput.DryLatexTypes;
        bill = selectedBill;
        id = bill.Id;
        TestDisplay();
    }
    private void TestDisplay()
    {
        //retreive data from database
        TitleLabel.Text = bill.Type == 1 ? "แก้ไขบิลยางแผ่น" : "แก้ไขบิลขี้ยาง";
        NameInput.Text = bill.Name;
        WeightInput.Text = bill.TotalWeight;
        BucketInput.Text = bill.Bucket;
        DeductInput.Text = bill.Deduct;
        PriceInput.Text = bill.Price;
        TotalInput.Text = bill.Total;

        // old bills can have an empty or unknown split value; selecting nothing used to crash the save buttons
        if (Dividened.Items.Contains(bill.Divide))
            Dividened.SelectedItem = bill.Divide;
        else
            Dividened.SelectedIndex = 0;

        // ยางแผ่น has no kind. Old ขี้ยาง bills have none yet, so the picker stays empty and must be chosen before saving
        DryLatexTypeLabel.IsVisible = bill.Type == 0;
        DryLatexTypePicker.IsVisible = bill.Type == 0;
        if (bill.Type == 0 && bill.DryLatexType != null && BillInput.DryLatexTypes.Contains(bill.DryLatexType))
            DryLatexTypePicker.SelectedItem = bill.DryLatexType;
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

    // checks the form (same INP-xx rules as the server) and builds what the server expects;
    // shows the problem and returns null if something is wrong
    private async Task<object?> ReadForm()
    {
        string? dryLatexType = bill.Type == 0 ? DryLatexTypePicker.SelectedItem?.ToString() : null;
        AppError? inputError = BillInput.Check(WeightInput.Text, BucketInput.Text, DeductInput.Text, PriceInput.Text,
            out BillNumbers numbers)
            ?? BillInput.CheckDryLatexType(bill.Type, dryLatexType);
        if (inputError != null)
        {
            await ErrorDialog.ShowAsync(this, inputError);
            return null;
        }

        return new
        {
            Id = id,
            Name = NameInput.Text,
            TotalWeight = numbers.Weight,
            Bucket = numbers.Bucket,
            Deduct = numbers.Deduct,
            Price = numbers.Price,
            Total = "",//recalculate in the backend
            Divide = Dividened.SelectedItem?.ToString() ?? "ไม่แบ่ง",
            Type = bill.Type,
            DryLatexType = dryLatexType
        };
    }

    private async Task SaveAndPrint()
    {
        object? data = await ReadForm();
        if (data == null)
            return;

        try
        {
            TotalInput.Text = await Api.PostAsync("api/Print/EditDataAndPrint", data, Api.PrintTimeout);
            await DisplayAlertAsync("สำเร็จ", "บันทึกการแก้ไขและปริ้นใบเสร็จแล้ว", "ตกลง");
        }
        catch (Exception ex)
        {
            await ErrorDialog.ShowAsync(this, ex);
        }
    }

    private async Task SaveEdit()
    {
        object? data = await ReadForm();
        if (data == null)
            return;

        try
        {
            TotalInput.Text = await Api.PostAsync("api/Print/EditData", data);
            await DisplayAlertAsync("สำเร็จ", "บันทึกสำเร็จ", "ตกลง");
        }
        catch (Exception ex)
        {
            await ErrorDialog.ShowAsync(this, ex);
        }
    }

    private async Task DeleteBill()
    {
        bool confirmed = await DisplayAlertAsync("ยืนยันการลบ",
            $"ลบบิลของ {bill.Name} ใช่หรือไม่?\nลบแล้วกู้คืนไม่ได้", "ลบ", "ยกเลิก");
        if (!confirmed)
            return;

        try
        {
            await Api.DeleteAsync($"api/Print/Delete/{bill.Id}");
            await DisplayAlertAsync("สำเร็จ", "ลบบิลสำเร็จ", "ตกลง");
            await Navigation.PopAsync();
        }
        catch (Exception ex)
        {
            await ErrorDialog.ShowAsync(this, ex);
        }
    }
}
