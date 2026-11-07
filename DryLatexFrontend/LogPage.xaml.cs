namespace DryLatexApp;

// "บันทึกปัญหา" tab: every problem shown on this device, newest first, with how to fix it (see ErrorLogBook)
public partial class LogPage : ContentPage
{
    public LogPage()
    {
        InitializeComponent();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        ShowLog();
    }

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
