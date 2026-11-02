namespace DryLatexApp
{
    public partial class MainPage : ContentPage
    {
        int count;
        string selectedCategory;
        string color;
        public MainPage()
        {
            InitializeComponent();
            Dividened.SelectedIndex = 0;
            LatexType.SelectedIndex = 0;
        }


        private async void OnCounterClicked(object sender, EventArgs e)
        {
            // lock the button until the server answers, so a double tap can't save and print the bill twice
            CounterBtn.IsEnabled = false;
            CounterBtn.Text = "กำลังปริ้น...";
            try
            {
                await SendBill();
            }
            finally
            {
                CounterBtn.Text = "ปริ้น";
                CounterBtn.IsEnabled = true;
            }
        }

        private async Task SendBill()
        {
            int isSheet = 0;
            string name = NameInput.Text;
            string divideText = Dividened.SelectedItem?.ToString() ?? "ไม่แบ่ง"; //default to no dividened
            string typeText = LatexType.SelectedItem?.ToString() ?? "ขี้ยาง";
            // Default name if empty

            if (typeText == "ยางแผ่น")
            {
                //change from default
                isSheet = 1;
            }
            if (string.IsNullOrWhiteSpace(name))
            {
                name = "ลูกค้า";
            }

            // same checks (and INP-xx codes) as the server, so mistakes show up before anything is sent
            AppError? inputError = BillInput.Check(WeightInput.Text, BucketInput.Text, DeductInput.Text, PriceInput.Text,
                out BillNumbers numbers);
            if (inputError != null)
            {
                await ErrorDialog.ShowAsync(this, inputError);
                return;
            }

            //after data confirmation
            var data = new
            {
                Name = name,
                TotalWeight = numbers.Weight,
                Bucket = numbers.Bucket,
                Deduct = numbers.Deduct,
                Price = numbers.Price,
                Total = "",
                Divide = divideText,
                Type = isSheet
            };

            try
            {
                await Api.PostAsync("api/print", data, Api.PrintTimeout);
                await DisplayAlert("สำเร็จ", "ปริ้นใบเสร็จและบันทึกบิลแล้ว", "ตกลง");
                ResetPage(); //reset the whole page blank after save data
            }
            catch (Exception ex)
            {
                // keep what was typed so the bill can be sent again once the problem is fixed
                await ErrorDialog.ShowAsync(this, ex);
            }
        }

        public static async Task ShowSummary(Page page)
        {
            try
            {
                string result = await Api.PostAsync("api/Print/end-day");
                await page.DisplayAlert("รวมยอดบิล", result, "ตกลง");
            }
            catch (Exception ex)
            {
                await ErrorDialog.ShowAsync(page, ex);
            }
        }

        private async void EditBtn_Clicked(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new EditList());
        }
        private void ResetPage()
        {
            LatexType.SelectedIndex = 0;
            NameInput.Text = null;
            WeightInput.Text = null;
            BucketInput.Text = null;
            DeductInput.Text = null;
            PriceInput.Text = null;

        }
    }
    

}
