using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DLS.Description;
using DLS.Graphics;
using DLS.SaveSystem;
using UnityEngine;

namespace DLS.Game
{
	public static class Main
	{
		public static readonly Version DLSVersion = new(2, 1, 6);
		public static readonly Version DLSVersion_EarliestCompatible = new(2, 0, 0);
		public const string LastUpdatedString = "5 May 2025";
		public static AppSettings ActiveAppSettings;

		public static Project ActiveProject { get; private set; }

		public static Vector2Int FullScreenResolution => new(Display.main.systemWidth, Display.main.systemHeight);
		public static AudioState audioState;

		public static void Init(AudioState audioState)
		{
			Serializer.ErrorLogger = message => Debug.LogError(message);
			SavePaths.EnsureDirectoryExists(SavePaths.ProjectsPath);
			SaveAndApplyAppSettings(Loader.LoadAppSettings());
			Main.audioState = audioState;
		}

		public static void Update()
		{
			bool measure = FrontendBenchmark.Running;
			long start = measure ? FrontendBenchmark.Stamp : 0;
			long projectTicks = 0, worldTicks = 0;
			if (UIDrawer.ActiveMenu != UIDrawer.MenuType.MainMenu)
			{
				CameraController.Update();
				ActiveProject.Update();

				InteractionState.ClearFrame();
				if (FrontendBenchmark.Mode is 6 or 7) CameraController.activeView.OrthoSize = 3;
				if (FrontendBenchmark.Mode is 5 or 7)
					CameraController.activeView.Pos = new Vector2(Mathf.Sin(Time.unscaledTime * 2) * 3, Mathf.Cos(Time.unscaledTime * 2) * 2);
				long beforeWorld = measure ? FrontendBenchmark.Stamp : 0;
				projectTicks = beforeWorld - start;
				if (!measure || FrontendBenchmark.Mode >= 2)
					WorldDrawer.DrawWorld(ActiveProject);
				worldTicks = measure ? FrontendBenchmark.Stamp - beforeWorld : 0;
			}

			long uiStart = measure ? FrontendBenchmark.Stamp : 0;
			if (!measure || FrontendBenchmark.Mode >= 4 || FrontendBenchmark.Mode == 2)
				UIDrawer.Draw();
			HandleGlobalInput();
			if (measure) FrontendBenchmark.Sample(start, projectTicks, worldTicks, FrontendBenchmark.Stamp - uiStart);
		}


		public static void SaveAndApplyAppSettings(AppSettings newSettings)
		{
			// Save new settings
			ActiveAppSettings = newSettings;
			Saver.SaveAppSettings(newSettings);
			// Apply settings to app
			int width = newSettings.fullscreenMode is DlsFullScreenMode.Windowed ? newSettings.ResolutionX : FullScreenResolution.x;
			int height = newSettings.fullscreenMode is DlsFullScreenMode.Windowed ? newSettings.ResolutionY : FullScreenResolution.y;
			Screen.SetResolution(width, height, (FullScreenMode)newSettings.fullscreenMode);
			QualitySettings.vSyncCount = newSettings.VSyncEnabled ? 1 : 0;
		}

		public static void LoadMainMenu()
		{
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.MainMenu);
		}

		public static void CreateOrLoadProject(string projectName, string startupChipName = "")
		{
			if (Loader.ProjectExists(projectName)) ActiveProject = LoadProject(projectName);
			else ActiveProject = CreateProject(projectName);

			ActiveProject.audioState = audioState;
			ActiveProject.LoadDevChipOrCreateNewIfDoesntExist(startupChipName);
			if (FrontendBenchmark.Running) FrontendBenchmark.ConfigureProject(ActiveProject);
			ActiveProject.StartSimulation();
			UIDrawer.SetActiveMenu(UIDrawer.MenuType.None);
		}

		static Project CreateProject(string projectName)
		{
			ProjectDescription initialDescription = new()
			{
				ProjectName = projectName,
				DLSVersion_LastSaved = DLSVersion.ToString(),
				DLSVersion_EarliestCompatible = DLSVersion_EarliestCompatible.ToString(),
				CreationTime = DateTime.Now,
				Prefs_ChipPinNamesDisplayMode = PreferencesMenu.DisplayMode_OnHover,
				Prefs_MainPinNamesDisplayMode = PreferencesMenu.DisplayMode_OnHover,
				Prefs_SimTargetStepsPerSecond = 1000,
				Prefs_SimStepsPerClockTick = 250,
				Prefs_SimPaused = false,
				AllCustomChipNames = Array.Empty<string>(),
				StarredList = BuiltinCollectionCreator.GetDefaultStarredList().ToList(),
				ChipCollections = new List<ChipCollection>(BuiltinCollectionCreator.CreateDefaultChipCollections())
			};

			Saver.SaveProjectDescription(initialDescription);
			return LoadProject(projectName);
		}

		public static void OpenSaveDataFolderInFileBrowser()
		{
			try
			{
				string path = SavePaths.AllData;

				if (!Directory.Exists(path)) throw new Exception("Path does not not exist: " + path);

				path = path.Replace("\\", "/");
				string url = "file://" + (path.StartsWith("/") ? path : "/" + path);
				Application.OpenURL(url);
			}
			catch (Exception e)
			{
				Debug.LogError("Error opening folder: " + e.Message);
			}
		}

		static Project LoadProject(string projectName) => Loader.LoadProject(projectName);

		static void HandleGlobalInput()
		{
			if (KeyboardShortcuts.OpenSaveDataFolderShortcutTriggered) OpenSaveDataFolderInFileBrowser();
		}

		public class Version
		{
			public readonly int Major;
			public readonly int Minor;
			public readonly int Patch;

			public Version(int major, int minor, int patch)
			{
				Major = major;
				Minor = minor;
				Patch = patch;
			}

			public int ToInt() => Major * 100000 + Minor * 1000 + Patch;

			public static Version Parse(string versionString)
			{
				string[] versionParts = versionString.Split('.');
				int major = int.Parse(versionParts[0]);
				int minor = int.Parse(versionParts[1]);
				int patch = int.Parse(versionParts[2]);
				return new Version(major, minor, patch);
			}

			public static bool TryParse(string versionString, out Version version)
			{
				try
				{
					version = Parse(versionString);
					return true;
				}
				catch
				{
					version = null;
					return false;
				}
			}

			public override string ToString() => $"{Major}.{Minor}.{Patch}";
		}
	}
}
