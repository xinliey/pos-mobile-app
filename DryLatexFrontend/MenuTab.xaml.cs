namespace DryLatexApp;

public partial class MenuTab : TabbedPage
{
	// tab titles are small by default on Android and MAUI has no setting for it
	private const float TabTextSize = 22;
	private const string LogTitle = "บันทึกปัญหา";

	public MenuTab()
	{
		InitializeComponent();
		// the native tab bar only exists once the page is on screen; Android can rebuild it later, so re-apply on tab change too
		Loaded += (_, _) =>
		{
			ErrorLogBook.Changed -= OnLogChanged;   // Loaded can come more than once
			ErrorLogBook.Changed += OnLogChanged;
			ShowProblemCount();
			Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(500), StyleTabs);
		};
		Unloaded += (_, _) => ErrorLogBook.Changed -= OnLogChanged;
		CurrentPageChanged += (_, _) => StyleTabs();
	}

	// the log can change from the background problem check, so hop to the main thread
	private void OnLogChanged() => MainThread.BeginInvokeOnMainThread(ShowProblemCount);

	// "บันทึกปัญหา (2)" in red while there are problems; back to normal once they are fixed or clear themselves
	private void ShowProblemCount()
	{
		if (Children.OfType<LogPage>().FirstOrDefault() is not LogPage log)
			return;
		int count = ErrorLogBook.Count;
		log.Title = count > 0 ? $"{LogTitle} ({count})" : LogTitle;
		// after the title change has reached the native tab
		Dispatcher.Dispatch(StyleTabs);
	}

	private void StyleTabs()
	{
#if ANDROID
		try
		{
			Android.Views.View? root = Platform.CurrentActivity?.Window?.DecorView;
			if (FindTabLayout(root) is not Google.Android.Material.Tabs.TabLayout tabs)
				return;

			int logIndex = Children.IndexOf(Children.OfType<LogPage>().FirstOrDefault()!);
			bool hasProblems = ErrorLogBook.Count > 0;

			// colors follow the selected tab
			var normal = new Android.Content.Res.ColorStateList(
				new[] { new[] { Android.Resource.Attribute.StateSelected }, Array.Empty<int>() },
				new int[] { Android.Graphics.Color.ParseColor("#512BD4"), Android.Graphics.Color.ParseColor("#666666") });
			var alert = new Android.Content.Res.ColorStateList(
				new[] { new[] { Android.Resource.Attribute.StateSelected }, Array.Empty<int>() },
				new int[] { Android.Graphics.Color.ParseColor("#B00020"), Android.Graphics.Color.ParseColor("#D32F2F") });

			for (int i = 0; i < tabs.TabCount; i++)
			{
				Google.Android.Material.Tabs.TabLayout.Tab? tab = tabs.GetTabAt(i);
				if (tab == null)
					continue;

				// The tab bar resets the size of its own text on every layout, so each tab gets our own TextView instead.
				// Id text1 makes the tab bar keep putting the page title in it.
				bool created = false;
				if (tab.CustomView is not Android.Widget.TextView text)
				{
					created = true;
					text = new Android.Widget.TextView(tabs.Context)
					{
						Id = Android.Resource.Id.Text1,
						Gravity = Android.Views.GravityFlags.Center,
					};
					text.SetTextSize(Android.Util.ComplexUnitType.Sp, TabTextSize);
					text.SetMaxLines(1);
					text.Text = tab.Text;
					tab.SetCustomView(text);
				}

				// only restyle a tab whose look changes: this also runs on every tab switch, while the page slides
				bool warn = i == logIndex && hasProblems;
				if (!created && text.Typeface?.IsBold == warn)
					continue;
				text.SetTextColor(warn ? alert : normal);
				text.SetTypeface(null, warn ? Android.Graphics.TypefaceStyle.Bold : Android.Graphics.TypefaceStyle.Normal);
			}
		}
		catch (Exception ex)
		{
			// only looks: never let this break the app
			System.Diagnostics.Debug.WriteLine($"Could not style the tabs: {ex}");
		}
#endif
	}

#if ANDROID
	private static Google.Android.Material.Tabs.TabLayout? FindTabLayout(Android.Views.View? view)
	{
		if (view is Google.Android.Material.Tabs.TabLayout tabs)
			return tabs;
		if (view is Android.Views.ViewGroup group)
		{
			for (int i = 0; i < group.ChildCount; i++)
			{
				if (FindTabLayout(group.GetChildAt(i)) is Google.Android.Material.Tabs.TabLayout found)
					return found;
			}
		}
		return null;
	}
#endif
}
