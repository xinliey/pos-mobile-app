namespace DryLatexApp;

// "บันทึกปัญหา" tab: problems on this device that are not fixed yet, newest first, with how to fix them (see ErrorLogBook).
// Problems that fix themselves drop off the list while it is open.
public partial class LogPage : ContentPage
{
    public LogPage()
    {
        InitializeComponent();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        ErrorLogBook.Changed += OnLogChanged;
        ShowLog();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        ErrorLogBook.Changed -= OnLogChanged;
    }

    // can come from the background problem check
    private void OnLogChanged() => MainThread.BeginInvokeOnMainThread(ShowLog);

    private void ShowLog()
    {
        List<LogEntry> entries = ErrorLogBook.Entries;
        LogView.ItemsSource = entries;
        EmptyLabel.IsVisible = entries.Count == 0;
    }

    private async void ClearBtn_Clicked(object? sender, EventArgs e)
    {
        bool confirmed = await DisplayAlertAsync("ล้างบันทึก", "ลบปัญหาทั้งหมดในบันทึกของเครื่องนี้ใช่หรือไม่?", "ลบ", "ยกเลิก");
        if (!confirmed)
            return;
        ErrorLogBook.Clear();
        ShowLog();
    }
}
