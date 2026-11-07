namespace DryLatexApp
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();
            // problems in the "บันทึกปัญหา" tab clear themselves once the server/printer works again
            ProblemWatcher.Start();
        }

        // .NET 9+ way to set the first page (setting MainPage is obsolete)
        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new MenuTab());
        }
    }
}
