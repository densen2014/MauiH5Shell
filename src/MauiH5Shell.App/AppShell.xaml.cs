namespace MauiH5Shell.App;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();
#if DENSENDOCK_COURSE
		Title = "DensenDock Course";
#else
		Title = "DensenDock";
#endif
	}
}
