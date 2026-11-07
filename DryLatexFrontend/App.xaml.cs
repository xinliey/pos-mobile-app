namespace DryLatexApp
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();
        }

        // .NET 9+ way to set the first page (setting MainPage is obsolete)
        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new MenuTab());
        }
    }
}
