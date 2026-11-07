namespace DryLatexApp;

public partial class MenuTab : TabbedPage
{
	// tab titles are small by default on Android and MAUI has no setting for it
	private const float TabTextSize = 22;

	public MenuTab()
	{
		InitializeComponent();
		// the native tab bar only exists once the page is on screen; Android can rebuild it later, so re-apply on tab change too
		Loaded += (_, _) =>
		{
			Dispatcher.Dispatch(EnlargeTabText);
			Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(500), EnlargeTabText);
		};
		CurrentPageChanged += (_, _) => EnlargeTabText();
	}

	private void EnlargeTabText()
	{
#if ANDROID
		try
		{
			Android.Views.View? root = Platform.CurrentActivity?.Window?.DecorView;
			if (FindTabLayout(root) is not Google.Android.Material.Tabs.TabLayout tabs)
				return;

			// The tab bar resets the size of its own text on every layout, so each tab gets our own TextView instead.
			// Id text1 makes the tab bar keep putting the page title in it; colors follow the selected tab.
			var colors = new Android.Content.Res.ColorStateList(
				new[] { new[] { Android.Resource.Attribute.StateSelected }, Array.Empty<int>() },
				new int[] { Android.Graphics.Color.ParseColor("#512BD4"), Android.Graphics.Color.ParseColor("#666666") });

			for (int i = 0; i < tabs.TabCount; i++)
			{
				Google.Android.Material.Tabs.TabLayout.Tab? tab = tabs.GetTabAt(i);
				if (tab == null || tab.CustomView is Android.Widget.TextView)
					continue;

				var text = new Android.Widget.TextView(tabs.Context)
				{
					Id = Android.Resource.Id.Text1,
					Gravity = Android.Views.GravityFlags.Center,
				};
				text.SetTextSize(Android.Util.ComplexUnitType.Sp, TabTextSize);
				text.SetTextColor(colors);
				text.SetMaxLines(1);
				text.Text = tab.Text;
				tab.SetCustomView(text);
			}
		}
		catch (Exception ex)
		{
			// only looks: never let this break the app
			System.Diagnostics.Debug.WriteLine($"Could not enlarge tab text: {ex}");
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
