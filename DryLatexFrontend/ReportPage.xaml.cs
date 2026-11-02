namespace DryLatexApp;

// "สรุปยอด" tab: today's totals per type and the list of every bill, loaded each time the tab is opened
public partial class ReportPage : ContentPage
{
    bool loading;

    public ReportPage()
    {
        InitializeComponent();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        LoadReport();
    }

    private void Refresher_Refreshing(object sender, EventArgs e) => LoadReport();

    private void RefreshBtn_Clicked(object sender, EventArgs e) => LoadReport();

    private async void LoadReport()
    {
        // setting IsRefreshing below raises Refreshing again, this flag stops the second load
        if (loading)
            return;
        loading = true;
        Refresher.IsRefreshing = true;

        // async void: any exception that escapes here closes the app, so catch everything
        try
        {
            DailyReport report = await Api.GetAsync<DailyReport>("api/Print/daily-report");
            Show(report);
        }
        catch (Exception ex)
        {
            // keep showing the last report we had
            await ErrorDialog.ShowAsync(this, ex);
        }
        finally
        {
            Refresher.IsRefreshing = false;
            loading = false;
        }
    }

    private void Show(DailyReport report)
    {
        DateLabel.Text = $"วันที่ {report.Date:dd/MM/yyyy}  (อัปเดต {DateTime.Now:HH:mm})";

        ShowTotals(report.Normal, NormalCountLabel, NormalWeightLabel, NormalAmountLabel);
        ShowTotals(report.Sheet, SheetCountLabel, SheetWeightLabel, SheetAmountLabel);

        AllCountLabel.Text = $"{report.Normal.Count + report.Sheet.Count} บิล";
        AllAmountLabel.Text = ReportText.Money(report.Normal.Amount + report.Sheet.Amount);

        EmptyLabel.IsVisible = report.Bills.Count == 0;
        BillsView.ItemsSource = report.Bills;
    }

    private static void ShowTotals(ReportTotals totals, Label count, Label weight, Label amount)
    {
        count.Text = $"{totals.Count} บิล";
        weight.Text = $"น้ำหนักสุทธิ {ReportText.Weight(totals.Weight)} กก";
        amount.Text = ReportText.Money(totals.Amount);
    }
}
