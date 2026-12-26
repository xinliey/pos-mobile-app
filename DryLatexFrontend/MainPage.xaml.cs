namespace DryLatexApp
{
    public partial class MainPage : ContentPage
    {
        int count;
        string selectedCategory;
        string color;
        string? askedForDate;     // the start-of-day price page opens once per day (per app start)
        string? autoFilledPrice;  // what FillPrice last wrote, so a typed price is told apart from it
        bool checkingPrices;

        public MainPage()
        {
            InitializeComponent();
            DryLatexTypePicker.ItemsSource = BillInput.DryLatexTypes;
            Dividened.SelectedIndex = 0;
            LatexType.SelectedIndex = 0;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            if (checkingPrices)
                return;
            checkingPrices = true;

            // async void: any exception that escapes here closes the app, so catch everything
            try
            {
                DailyPrices prices = await PriceBook.LoadAsync();
                ShowPriceStatus();
                if (!prices.IsSet && askedForDate != prices.Date)
                {
                    // start of the day: nobody has set today's prices yet (on any phone)
                    askedForDate = prices.Date;
                    await OpenPricePage();
                }
                else if (string.IsNullOrWhiteSpace(PriceInput.Text) || PriceInput.Text == autoFilledPrice)
                {
                    // also replaces an older auto-filled price (changed on another phone); a typed price stays
                    FillPrice();
                }
            }
            catch (Exception ex)
            {
                await ErrorDialog.ShowAsync(this, ex);
            }
            finally
            {
                checkingPrices = false;
            }
        }

        private async void PriceBtn_Clicked(object sender, EventArgs e)
        {
            // async void: any exception that escapes here closes the app, so catch everything
            try
            {
                await PriceBook.LoadAsync();   // latest, maybe changed on another phone
                await OpenPricePage();
            }
            catch (Exception ex)
            {
                await ErrorDialog.ShowAsync(this, ex);
            }
        }

        private async Task OpenPricePage()
        {
            var page = new PricePage(PriceBook.Today!);
            await Navigation.PushModalAsync(page);
            if (await page.Closed)
            {
                ShowPriceStatus();
                FillPrice();   // the new price of the type that's already picked
            }
        }

        private void ShowPriceStatus()
        {
            DailyPrices? prices = PriceBook.Today;
            if (prices == null)
                return;
            PriceStatusLabel.Text = prices.IsSet
                ? $"ตั้งราคาวันที่ {PriceBook.DayText(prices.Date)} แล้ว"
                : "ยังไม่ได้ตั้งราคาวันนี้";
            PriceStatusLabel.TextColor = prices.IsSet ? Colors.Green : Colors.OrangeRed;
        }

        // puts today's price of the picked type in the price box; it can still be typed over
        private void FillPrice()
        {
            string? type = SelectedType() == 1 ? BillInput.Sheet : SelectedDryLatexType();
            decimal? price = type == null ? null : PriceBook.PriceOf(type);
            if (price != null)
            {
                autoFilledPrice = PriceBook.Text(price.Value);
                PriceInput.Text = autoFilledPrice;
            }
            else if (PriceInput.Text == autoFilledPrice)
            {
                // no price for the new type: don't leave the previous type's price in the box
                PriceInput.Text = null;
                autoFilledPrice = null;
            }
        }

        private void DryLatexTypePicker_SelectedIndexChanged(object sender, EventArgs e) => FillPrice();


        private async void OnCounterClicked(object sender, EventArgs e)
        {
            // check the form before locking the button, so a typing mistake doesn't show "กำลังปริ้น..."
            // (same checks and INP-xx codes as the server, so mistakes show up before anything is sent)
            AppError? inputError = BillInput.Check(WeightInput.Text, BucketInput.Text, DeductInput.Text, PriceInput.Text,
                out BillNumbers numbers)
                ?? BillInput.CheckDryLatexType(SelectedType(), SelectedDryLatexType());
            if (inputError != null)
            {
                await ErrorDialog.ShowAsync(this, inputError);
                return;
            }

            // lock the button until the server answers, so a double tap can't save and print the bill twice
            // (nothing is awaited between the check above and here, so a second tap can't slip in)
            CounterBtn.IsEnabled = false;
            CounterBtn.Text = "กำลังปริ้น...";
            Content.IsEnabled = false;   // the next bill typed now would mix with this one, or be wiped after it
            try
            {
                await SendBill(numbers);
            }
            finally
            {
                CounterBtn.Text = "ปริ้น";
                CounterBtn.IsEnabled = true;
                Content.IsEnabled = true;
            }
        }

        // 0 = ขี้ยาง, 1 = ยางแผ่น
        private int SelectedType() => LatexType.SelectedItem?.ToString() == "ยางแผ่น" ? 1 : 0;

        // จอกขาว, ก้อนแห้ง, ... or null for ยางแผ่น (and when nothing is picked yet)
        private string? SelectedDryLatexType() => SelectedType() == 0 ? DryLatexTypePicker.SelectedItem?.ToString() : null;

        private void LatexType_SelectedIndexChanged(object sender, EventArgs e)
        {
            // ยางแผ่น has no kind, so hide the picker for it
            DryLatexTypeRow.IsVisible = SelectedType() == 0;
            FillPrice();
        }

        private async Task SendBill(BillNumbers numbers)
        {
            int isSheet = SelectedType();
            string name = NameInput.Text;
            string divideText = Dividened.SelectedItem?.ToString() ?? "ไม่แบ่ง"; //default to no dividened
            // Default name if empty

            if (string.IsNullOrWhiteSpace(name))
            {
                name = "ลูกค้า";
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
                Type = isSheet,
                DryLatexType = SelectedDryLatexType()
            };

            try
            {
                // an auto-filled price can be old: changed on another phone, or the app stayed open overnight
                if (PriceInput.Text == autoFilledPrice)
                {
                    try
                    {
                        await PriceBook.LoadAsync();
                    }
                    catch (AppErrorException ex)
                    {
                        // the server answers but can't read the price (database down): printing can still work, so ask.
                        // no server at all (NET-01/02) can't print either, that goes to the catch below
                        ErrorLogBook.Add(ex.Error);
                        if (!await DisplayAlertAsync($"ตรวจราคาไม่ได้ [{ex.Error.Code}]",
                            $"{ex.Error.Message}\nราคา {numbers.Price} บาท เป็นราคาของวันที่ {PriceBook.DayText(PriceBook.Today?.Date)} อาจเปลี่ยนไปแล้ว\n" +
                            "ถ้าปริ้นตอนนี้ บิลอาจไม่ถูกบันทึก ต้องจดบิลไว้ด้วย\n\nจะปริ้นด้วยราคานี้หรือไม่?", "ปริ้น", "ยกเลิก"))
                            return;
                    }
                    ShowPriceStatus();
                    FillPrice();
                    if (PriceInput.Text != numbers.Price)
                    {
                        await DisplayAlertAsync("ตรวจราคาก่อนปริ้น",
                            "ราคาวันนี้เปลี่ยนไป หรือยังไม่ได้ตั้ง\nบิลนี้ยังไม่ถูกปริ้น ตรวจราคาแล้วกดปริ้นอีกครั้ง", "ตกลง");
                        return;
                    }
                }

                string total = await Api.PostAsync("api/print", data, Api.PrintTimeout);
                await DisplayAlertAsync("สำเร็จ", $"ปริ้นใบเสร็จและบันทึกบิลแล้ว\nยอดเงิน {total} บาท", "ตกลง");
                ResetPage(); //reset the whole page blank after save data
            }
            catch (Exception ex)
            {
                // keep what was typed so the bill can be sent again once the problem is fixed
                await ErrorDialog.ShowAsync(this, ex);
            }
        }

        private async void EditBtn_Clicked(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new EditList());
        }
        private void ResetPage()
        {
            if (SelectedType() == 1)
                DryLatexTypePicker.SelectedIndex = -1;   // after ยางแผ่น, pick the kind again: the old one is easy to miss
            LatexType.SelectedIndex = 0;
            NameInput.Text = null;
            WeightInput.Text = null;
            BucketInput.Text = null;
            DeductInput.Text = null;
            PriceInput.Text = null;
            Dividened.SelectedIndex = 0;   // the next customer must not get this one's split
            FillPrice();   // a ขี้ยาง kind stays picked, so the next bill starts with its price

        }
    }
    

}
