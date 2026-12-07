namespace DLS.Description
{
	public struct AppSettings
	{
		public int ResolutionX;
		public int ResolutionY;
		public DlsFullScreenMode fullscreenMode;
		public bool VSyncEnabled;

		public static AppSettings Default() =>
			new AppSettings
			{
				ResolutionX = 1920,
				ResolutionY = 1080,
				fullscreenMode = DlsFullScreenMode.FullScreenWindow,
				VSyncEnabled = true
			};
	}
}
