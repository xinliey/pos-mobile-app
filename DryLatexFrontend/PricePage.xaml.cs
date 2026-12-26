namespace DryLatexApp;

// Popup to set today's price of every type of rubber.
// At the start of the day it is pre-filled with the last day's prices: change what's different, or just save.
// Opened again later, it changes today's prices; the server keeps the first price and notes the time of each change.
public partial class PricePage : ContentPage
{
    private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
    private readonly TaskCompletionSource<bool> closed = new TaskCompletionSource<bool>();
    private readonly HashSet<string> changed = new HashSet<string>();   // types typed over on this page

    // true when the prices were saved, false when the page was closed without saving
    public Task<bool> Closed => closed.Task;

    public PricePage(DailyPrices prices)
    {
        InitializeComponent();

        TitleLabel.Text = $"ราคายางวันที่ {PriceBook.DayText(prices.Date)}";
        HintLabel.Text = prices.IsSet
            ? "แก้ราคาที่เปลี่ยนแล้วกดบันทึก ระบบจะเก็บราคาแรกไว้และบันทึกเวลาที่แก้"
            : prices.BasedOn != null
                ? $"ราคาตั้งต้นจากวันที่ {PriceBook.DayText(prices.BasedOn)}  แก้ราคาที่เปลี่ยน หรือกดบันทึกเพื่อใช้ราคาเดิม"
                : "ยังไม่มีราคาของวันก่อน กรอกราคาของแต่ละชนิดแล้วกดบันทึก";

        // a landscape tablet (wider than 1000) gets two columns so every type fits without scrolling
        DisplayInfo screen = DeviceDisplay.MainDisplayInfo;
        double screenWidth = screen.Width / screen.Density;
        double screenHeight = screen.Height / screen.Density;
        int columns = screenWidth >= 1000 ? 2 : 1;
        int rowsPerColumn = (BillInput.PriceTypes.Length + columns - 1) / columns;
        RowsScroll.MaximumHeightRequest = Math.Max(300, screenHeight - 260);

        for (int c = 0; c < columns; c++)
            PriceGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        for (int r = 0; r < rowsPerColumn; r++)
            PriceGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        // down the first column, then down the second (จอก..., ก้อน... on the left; the rest on the right)
        for (int i = 0; i < BillInput.PriceTypes.Length; i++)
        {
            string type = BillInput.PriceTypes[i];
            PriceGrid.Add(PriceCell(type, prices.Prices.FirstOrDefault(p => p.LatexType == type)), i / rowsPerColumn, i % rowsPerColumn);
        }
    }

    // type | price box | บาท, with the first price + "changed at" note underneath (only when changed today)
    private Grid PriceCell(string type, PriceItem? item)
    {
        // big numbers: this is read and typed at the start of every day
        var entry = new Entry
        {
            Text = item?.Price is decimal price ? PriceBook.Text(price) : "",
            Placeholder = "ราคา",
            Keyboard = Keyboard.Numeric,
            FontSize = 36,
            FontAttributes = FontAttributes.Bold,
            HorizontalTextAlignment = TextAlignment.End,
        };
        entry.TextChanged += (_, _) => changed.Add(type);
        entries[type] = entry;

        var cell = new Grid
        {
            ColumnSpacing = 15,
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(new GridLength(180)),
                new ColumnDefinition(GridLength.Auto),
            },
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
            },
        };
        cell.Add(new Label { Text = type, FontSize = 30, VerticalOptions = LayoutOptions.Center }, 0, 0);
        cell.Add(entry, 1, 0);
        cell.Add(new Label { Text = "บาท", FontSize = 26, TextColor = Colors.Gray, VerticalOptions = LayoutOptions.Center }, 2, 0);

        if (item?.Remark != null && item.FirstPrice is decimal first)
        {
            var note = new Label
            {
                Text = $"ราคาแรก {PriceBook.Text(first)} · {item.Remark}",
                FontSize = 18,
                TextColor = Colors.Gray,
            };
            cell.Add(note, 0, 1);
            Grid.SetColumnSpan(note, 3);
        }
        return cell;
    }

    private async void SaveBtn_Clicked(object? sender, EventArgs e)
    {
        // check every box before sending anything (same INP-04 as a wrong price on a bill)
        var items = new List<PriceItem>();
        foreach (string type in BillInput.PriceTypes)
        {
            if (!BillInput.TryReadPrice(entries[type].Text, out decimal? price))
            {
                AppError error = AppErrors.InvalidPrice;
                error.Note = $"ชนิด: {type}";
                await ErrorDialog.ShowAsync(this, error);
                return;
            }
            items.Add(new PriceItem { LatexType = type, Price = price });
        }

        SaveBtn.IsEnabled = false;
        CloseBtn.IsEnabled = false;
        // async void: any exception that escapes here closes the app, so catch everything
        try
        {
            // set by now, maybe on another phone while this page was open: a box not changed here must not undo that
            if ((await PriceBook.LoadAsync()).IsSet)
                items.RemoveAll(i => !changed.Contains(i.LatexType));
            await PriceBook.SaveAsync(items);
            closed.TrySetResult(true);
            await Navigation.PopModalAsync();
        }
        catch (Exception ex)
        {
            await ErrorDialog.ShowAsync(this, ex);
        }
        finally
        {
            SaveBtn.IsEnabled = true;
            CloseBtn.IsEnabled = true;
        }
    }

    private async void CloseBtn_Clicked(object? sender, EventArgs e)
    {
        closed.TrySetResult(false);
        try
        {
            await Navigation.PopModalAsync();
        }
        catch (Exception ex)
        {
            await ErrorDialog.ShowAsync(this, ex);
        }
    }

    // Android back button: same as ปิด
    protected override bool OnBackButtonPressed()
    {
        closed.TrySetResult(false);
        return base.OnBackButtonPressed();
    }
}
