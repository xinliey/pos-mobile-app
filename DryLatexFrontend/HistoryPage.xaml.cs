using System.Globalization;

namespace DryLatexApp;

// "ประวัติบิล" tab: bills of one day or a range of days, a search box (name / weight / type),
// and the totals of what's shown: weight of each kind, total weight and total money
public partial class HistoryPage : ContentPage
{
    List<ReportBill> loaded = new List<ReportBill>();   // every bill in the chosen days
    DateTime loadedFrom = DateTime.Today;
    DateTime loadedTo = DateTime.Today;
    bool loading;
    bool settingDates;   // DateSelected also fires when the code changes the pickers; ignore those

    public HistoryPage()
    {
        InitializeComponent();
        SetDays(DateTime.Today, DateTime.Today, range: false);
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Load();   // pick up bills added or edited in the other tabs
    }

    // ---------- choosing days ----------

    private void Today_Clicked(object sender, EventArgs e) => SetDaysAndLoad(DateTime.Today, DateTime.Today, range: false);

    private void Yesterday_Clicked(object sender, EventArgs e) => SetDaysAndLoad(DateTime.Today.AddDays(-1), DateTime.Today.AddDays(-1), range: false);

    private void Last7Days_Clicked(object sender, EventArgs e) => SetDaysAndLoad(DateTime.Today.AddDays(-6), DateTime.Today, range: true);

    private void ThisMonth_Clicked(object sender, EventArgs e) => SetDaysAndLoad(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), DateTime.Today, range: true);

    private void RangeCheck_CheckedChanged(object? sender, CheckedChangedEventArgs e)
    {
        if (settingDates)
            return;
        ShowRangeMode(RangeCheck.IsChecked);
        if (!RangeCheck.IsChecked)
            SetDays(Day(FromDate.Date), Day(FromDate.Date), range: false);
        Load();
    }

    private void Date_Selected(object? sender, DateChangedEventArgs e)
    {
        if (settingDates)
            return;
        // one day: "to" follows "from"
        if (!RangeCheck.IsChecked)
            SetDays(Day(FromDate.Date), Day(FromDate.Date), range: false);
        Load();
    }

    private void SetDaysAndLoad(DateTime from, DateTime to, bool range)
    {
        SetDays(from, to, range);
        Load();
    }

    private void SetDays(DateTime from, DateTime to, bool range)
    {
        settingDates = true;
        try
        {
            RangeCheck.IsChecked = range;
            FromDate.MaximumDate = DateTime.Today;   // every time: the app can stay open past midnight
            ToDate.MaximumDate = DateTime.Today;
            FromDate.Date = from;
            ToDate.Date = to;
            ShowRangeMode(range);
        }
        finally
        {
            settingDates = false;
        }
    }

    private void ShowRangeMode(bool range)
    {
        FromLabel.Text = range ? "ตั้งแต่" : "วันที่";
        ToLabel.IsVisible = range;
        ToDate.IsVisible = range;
    }

    // DatePicker.Date is DateTime in some MAUI versions and DateTime? in others; both overloads end up here
    private static DateTime Day(DateTime date) => date.Date;
    private static DateTime Day(DateTime? date) => (date ?? DateTime.Today).Date;

    // ---------- loading and showing ----------

    private void Refresher_Refreshing(object? sender, EventArgs e) => Load();

    private void SearchBox_TextChanged(object? sender, TextChangedEventArgs e) => ShowFiltered();

    private async void Load()
    {
        // setting IsRefreshing below raises Refreshing again, this flag stops the second load
        if (loading)
            return;

        DateTime from = Day(FromDate.Date);
        DateTime to = RangeCheck.IsChecked ? Day(ToDate.Date) : from;
        if (to < from || (to - from).TotalDays > 366)
        {
            await ErrorDialog.ShowAsync(this, AppErrors.InvalidDateRange);
            return;
        }

        loading = true;
        Refresher.IsRefreshing = true;

        // async void: any exception that escapes here closes the app, so catch everything
        try
        {
            // invariant culture: a Thai phone would otherwise send the Buddhist year (2569)
            string fromText = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string toText = to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            loaded = await Api.GetAsync<List<ReportBill>>($"api/Print/bills?from={fromText}&to={toText}");
            loadedFrom = from;
            loadedTo = to;
            ShowFiltered();
        }
        catch (Exception ex)
        {
            // keep showing what we had
            await ErrorDialog.ShowAsync(this, ex);
        }
        finally
        {
            Refresher.IsRefreshing = false;
            loading = false;
        }
    }

    // applies the search box to the loaded bills and recalculates the totals for exactly what's shown
    private void ShowFiltered()
    {
        string search = SearchBox.Text ?? "";
        List<ReportBill> shown = loaded.Where(b => b.Matches(search)).ToList();

        BillsView.ItemsSource = shown;
        EmptyLabel.IsVisible = shown.Count == 0;

        string range = loadedFrom == loadedTo
            ? $"{loadedFrom:dd/MM/yyyy}"
            : $"{loadedFrom:dd/MM/yyyy} – {loadedTo:dd/MM/yyyy}";
        RangeLabel.Text = string.IsNullOrWhiteSpace(search) ? range : $"{range}  ·  ค้นหา \"{search.Trim()}\"";

        // weight of each kind that has bills (the 8 ขี้ยาง kinds, ไม่ระบุ for old bills, ยางแผ่น), then the grand total
        List<string> kinds = BillInput.DryLatexTypes.Append("ไม่ระบุ").Append(BillInput.Sheet).ToList();

        SummaryRowsLayout.Children.Clear();
        foreach (string kind in kinds)
        {
            List<ReportBill> ofKind = shown.Where(b => b.KindName == kind).ToList();
            if (ofKind.Count > 0)
                SummaryRowsLayout.Children.Add(SummaryRows.Row(kind, ofKind.Count, ofKind.Sum(b => b.NetWeight), ofKind.Sum(b => b.Total), fontSize: 18));
        }
        SummaryRowsLayout.Children.Add(SummaryRows.Line());
        SummaryRowsLayout.Children.Add(SummaryRows.Row("รวมทั้งหมด", shown.Count,
            shown.Sum(b => b.NetWeight), shown.Sum(b => b.Total), bold: true, fontSize: 18));
    }
}
