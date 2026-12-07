using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DLS.Core.Platform;
using DLS.Description;

namespace DLS.Core.Persistence
{
	public sealed class CoreChipLibrary
	{
		public readonly List<ChipDescription> AllChips = new List<ChipDescription>();
		readonly HashSet<string> _builtinChipNames = new HashSet<string>(ChipDescription.NameComparer);
		readonly Dictionary<string, ChipDescription> _lookup = new Dictionary<string, ChipDescription>(ChipDescription.NameComparer);
		readonly List<ChipDescription> _hiddenChips = new List<ChipDescription>();

		public CoreChipLibrary(ChipDescription[] customChips, ChipDescription[] builtinChips)
		{
			foreach (ChipDescription chip in builtinChips)
			{
				bool hidden = ChipTypeHelper.IsBusTerminusType(chip.ChipType) || chip.ChipType == ChipType.dev_Ram_8Bit;
				if (hidden) _hiddenChips.Add(chip);
				else AllChips.Add(chip);
				_builtinChipNames.Add(chip.Name);
			}

			foreach (ChipDescription chip in customChips)
			{
				AllChips.Add(chip);
			}

			RebuildLookup();
		}

		void RebuildLookup()
		{
			_lookup.Clear();
			foreach (ChipDescription desc in AllChips) _lookup[desc.Name] = desc;
			foreach (ChipDescription desc in _hiddenChips) _lookup[desc.Name] = desc;
		}

		public bool IsBuiltinChip(string name) => _builtinChipNames.Contains(name);
		public bool HasChip(string name) => TryGetChipDescription(name, out _);
		public ChipDescription GetChipDescription(string name) => _lookup[name];
		public bool TryGetChipDescription(string name, out ChipDescription description) => _lookup.TryGetValue(name, out description);

		public void NotifyChipSaved(ChipDescription description)
		{
			bool found = false;
			for (int i = 0; i < AllChips.Count; i++)
			{
				if (AllChips[i].NameMatch(description.Name))
				{
					AllChips[i] = description;
					found = true;
					break;
				}
			}
			if (!found) AllChips.Add(description);
			RebuildLookup();
		}

		public string[] GetAllCustomChipNames()
		{
			List<string> list = new List<string>();
			foreach (ChipDescription chip in AllChips)
			{
				if (!IsBuiltinChip(chip.Name)) list.Add(chip.Name);
			}
			return list.ToArray();
		}
	}

	public sealed class LoadedProjectData
	{
		public ProjectDescription Description { get; }
		public CoreChipLibrary Library { get; }

		public LoadedProjectData(ProjectDescription description, CoreChipLibrary library)
		{
			Description = description;
			Library = library;
		}
	}

	public static class CoreUpgradeHelper
	{
		public static void ApplyVersionChanges(ChipDescription[] customChips, ChipDescription[] builtinChips)
		{
			DlsVersion defaultVersion = new DlsVersion(2, 0, 0);
			DlsVersion version_2_1_4 = new DlsVersion(2, 1, 4);

			foreach (ChipDescription chipDesc in customChips)
			{
				if (!DlsVersion.TryParse(chipDesc.DLSVersion, out DlsVersion chipVersion))
				{
					chipVersion = defaultVersion;
				}

				if (chipVersion.ToInt() <= version_2_1_4.ToInt())
				{
					UpdateChipPre_2_1_5(chipDesc);
					chipDesc.DLSVersion = version_2_1_4.ToString();
				}
			}
		}

		static void UpdateChipPre_2_1_5(ChipDescription chipDesc)
		{
			string ledName = ChipTypeHelper.GetName(ChipType.DisplayLED);

			if (chipDesc.InputPins != null)
			{
				for (int i = 0; i < chipDesc.InputPins.Length; i++)
				{
					chipDesc.InputPins[i].Colour = GetNewPinColour(chipDesc.InputPins[i].Colour);
				}
			}

			if (chipDesc.SubChips != null)
			{
				for (int i = 0; i < chipDesc.SubChips.Length; i++)
				{
					SubChipDescription subChipDesc = chipDesc.SubChips[i];

					if (ChipDescription.NameMatch(subChipDesc.Name, ledName) && (subChipDesc.InternalData == null || subChipDesc.InternalData.Length == 0))
					{
						chipDesc.SubChips[i].InternalData = BuiltinChipCatalogue.CreateDefaultInstanceData(ChipType.DisplayLED);
					}

					if (subChipDesc.OutputPinColourInfo == null) continue;
					for (int j = 0; j < subChipDesc.OutputPinColourInfo.Length; j++)
					{
						subChipDesc.OutputPinColourInfo[j].PinColour = GetNewPinColour(subChipDesc.OutputPinColourInfo[j].PinColour);
					}
				}
			}

			static PinColour GetNewPinColour(PinColour colOld)
			{
				int colourIndex = (int)colOld;
				if (colourIndex > 0) colourIndex++;
				return (PinColour)colourIndex;
			}
		}
	}

	public static class ProjectRepository
	{
		public static LoadedProjectData LoadFromDirectory(string projectDirectory, Func<ChipDescription[]> builtinFactory = null)
		{
			if (string.IsNullOrWhiteSpace(projectDirectory))
				throw new ArgumentException("Project directory cannot be empty.", nameof(projectDirectory));

			string descPath = Path.Combine(projectDirectory, StoragePathExtensions.ProjectFileName);
			if (!File.Exists(descPath))
				throw new FileNotFoundException("ProjectDescription.json not found.", descPath);

			ProjectDescription desc = Serializer.DeserializeProjectDescription(File.ReadAllText(descPath));
			desc.ProjectName = Path.GetFileName(Path.GetFullPath(projectDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

			if (desc.StarredList != null)
			{
				for (int i = 0; i < desc.StarredList.Count; i++)
				{
					StarredItem starred = desc.StarredList[i];
					starred.CacheDisplayStrings();
					desc.StarredList[i] = starred;
				}
			}

			if (desc.ChipCollections != null)
			{
				foreach (ChipCollection collection in desc.ChipCollections)
				{
					collection.UpdateDisplayStrings();
				}
			}

			string chipDirectoryPath = Path.Combine(projectDirectory, "Chips");
			string[] customNames = desc.AllCustomChipNames ?? Array.Empty<string>();
			if (!Directory.Exists(chipDirectoryPath) && customNames.Length > 0)
				throw new DirectoryNotFoundException(chipDirectoryPath);

			ChipDescription[] loadedChips = new ChipDescription[customNames.Length];
			HashSet<string> customChipNames = new HashSet<string>(ChipDescription.NameComparer);

			for (int i = 0; i < customNames.Length; i++)
			{
				string chipPath = Path.Combine(chipDirectoryPath, customNames[i] + ".json");
				string chipJson = File.ReadAllText(chipPath);
				ChipDescription chipDesc = Serializer.DeserializeChipDescription(chipJson);
				loadedChips[i] = chipDesc;
				customChipNames.Add(chipDesc.Name);
			}

			ChipDescription[] builtinChips = (builtinFactory ?? BuiltinChipCatalogue.CreateAllBuiltinChipDescriptions)();
			builtinChips = builtinChips.Where(b => !customChipNames.Contains(b.Name)).ToArray();

			CoreUpgradeHelper.ApplyVersionChanges(loadedChips, builtinChips);
			return new LoadedProjectData(desc, new CoreChipLibrary(loadedChips, builtinChips));
		}

		public static LoadedProjectData LoadFromStorage(IStoragePaths paths, string projectName, Func<ChipDescription[]> builtinFactory = null)
			=> LoadFromDirectory(paths.GetProjectPath(projectName), builtinFactory);

		public static void SaveToStorage(IStoragePaths paths, ProjectDescription projectDescription, IEnumerable<ChipDescription> customChips)
		{
			string projectDir = paths.GetProjectPath(projectDescription.ProjectName);
			string chipsDir = paths.GetChipsPath(projectDescription.ProjectName);
			Directory.CreateDirectory(projectDir);
			Directory.CreateDirectory(chipsDir);

			ProjectDescription toSave = projectDescription;
			toSave.LastSaveTime = DateTime.Now;
			toSave.DLSVersion_LastSaved = DlsVersion.Current.ToString();
			toSave.DLSVersion_EarliestCompatible = DlsVersion.EarliestCompatible.ToString();

			File.WriteAllText(paths.GetProjectDescriptionPath(projectDescription.ProjectName), Serializer.SerializeProjectDescription(toSave));

			foreach (ChipDescription chip in customChips)
			{
				if (chip.ChipType != ChipType.Custom) continue;
				string path = Path.Combine(chipsDir, chip.Name + ".json");
				File.WriteAllText(path, Serializer.SerializeChipDescription(chip));
			}
		}

		public static void CopyProjectToIsolatedStorage(string sourceProjectDir, IStoragePaths isolatedPaths, string targetProjectName)
		{
			string targetDir = isolatedPaths.GetProjectPath(targetProjectName);
			CopyDirectory(sourceProjectDir, targetDir, true);

			string descPath = Path.Combine(targetDir, StoragePathExtensions.ProjectFileName);
			if (File.Exists(descPath))
			{
				ProjectDescription desc = Serializer.DeserializeProjectDescription(File.ReadAllText(descPath));
				desc.ProjectName = targetProjectName;
				File.WriteAllText(descPath, Serializer.SerializeProjectDescription(desc));
			}
		}

		public static void CopyDirectory(string sourceDir, string destinationDir, bool recursive)
		{
			DirectoryInfo dir = new DirectoryInfo(sourceDir);
			if (!dir.Exists)
				throw new DirectoryNotFoundException($"Source directory not found: {dir.FullName}");

			DirectoryInfo[] dirs = dir.GetDirectories();
			Directory.CreateDirectory(destinationDir);

			foreach (FileInfo file in dir.GetFiles())
			{
				file.CopyTo(Path.Combine(destinationDir, file.Name), true);
			}

			if (recursive)
			{
				foreach (DirectoryInfo subDir in dirs)
				{
					CopyDirectory(subDir.FullName, Path.Combine(destinationDir, subDir.Name), true);
				}
			}
		}
	}
}
