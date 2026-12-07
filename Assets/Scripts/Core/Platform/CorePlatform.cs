using System;
using System.IO;
using System.Threading;

namespace DLS.Core.Platform
{
	public readonly struct DlsVersion
	{
		public readonly int Major;
		public readonly int Minor;
		public readonly int Patch;

		public static readonly DlsVersion Current = new DlsVersion(2, 1, 6);
		public static readonly DlsVersion EarliestCompatible = new DlsVersion(2, 0, 0);

		public DlsVersion(int major, int minor, int patch)
		{
			Major = major;
			Minor = minor;
			Patch = patch;
		}

		public int ToInt() => Major * 100000 + Minor * 1000 + Patch;

		public static bool TryParse(string versionString, out DlsVersion version)
		{
			if (string.IsNullOrWhiteSpace(versionString))
			{
				version = default;
				return false;
			}

			string[] parts = versionString.Split('.');
			if (parts.Length == 3 &&
			    int.TryParse(parts[0], out int major) &&
			    int.TryParse(parts[1], out int minor) &&
			    int.TryParse(parts[2], out int patch))
			{
				version = new DlsVersion(major, minor, patch);
				return true;
			}

			version = default;
			return false;
		}

		public override string ToString() => $"{Major}.{Minor}.{Patch}";
	}

	public interface IDlsLogger
	{
		void LogInfo(string message);
		void LogWarning(string message);
		void LogError(string message);
	}

	public sealed class NullDlsLogger : IDlsLogger
	{
		public static readonly NullDlsLogger Instance = new NullDlsLogger();
		public void LogInfo(string message) { }
		public void LogWarning(string message) { }
		public void LogError(string message) { }
	}

	public sealed class ConsoleDlsLogger : IDlsLogger
	{
		public static readonly ConsoleDlsLogger Instance = new ConsoleDlsLogger();
		public void LogInfo(string message) => Console.WriteLine(message);
		public void LogWarning(string message) => Console.Error.WriteLine("[WARN] " + message);
		public void LogError(string message) => Console.Error.WriteLine("[ERROR] " + message);
	}

	public interface IStoragePaths
	{
		string AllData { get; }
		string ProjectsPath { get; }
		string DeletedProjectsPath { get; }
		string AppSettingsPath { get; }
	}

	public static class StoragePathExtensions
	{
		public const string ProjectFileName = "ProjectDescription.json";

		public static string GetProjectPath(this IStoragePaths paths, string projectName)
			=> Path.Combine(paths.ProjectsPath, projectName);

		public static string GetDeletedProjectPath(this IStoragePaths paths, string projectName)
			=> Path.Combine(paths.DeletedProjectsPath, projectName);

		public static string GetChipsPath(this IStoragePaths paths, string projectName)
			=> Path.Combine(GetProjectPath(paths, projectName), "Chips");

		public static string GetDeletedChipsPath(this IStoragePaths paths, string projectName)
			=> Path.Combine(GetProjectPath(paths, projectName), "Deleted Chips");

		public static string GetProjectDescriptionPath(this IStoragePaths paths, string projectName)
			=> Path.Combine(GetProjectPath(paths, projectName), ProjectFileName);
	}

	/// <summary>
	/// Isolated storage root used by headless runs, differential tests, and benchmarks.
	/// Never touches the user's AppData/LocalLow DLS directory.
	/// </summary>
	public sealed class IsolatedStoragePaths : IStoragePaths
	{
		public string AllData { get; }
		public string ProjectsPath { get; }
		public string DeletedProjectsPath { get; }
		public string AppSettingsPath { get; }

		public IsolatedStoragePaths(string rootDirectory)
		{
			if (string.IsNullOrWhiteSpace(rootDirectory))
				throw new ArgumentException("Isolated storage root directory cannot be empty.", nameof(rootDirectory));

			AllData = Path.GetFullPath(rootDirectory);
			ProjectsPath = Path.Combine(AllData, "Projects");
			DeletedProjectsPath = Path.Combine(AllData, "Deleted Projects");
			AppSettingsPath = Path.Combine(AllData, "AppSettings.json");
		}

		public void EnsureDirectories()
		{
			Directory.CreateDirectory(AllData);
			Directory.CreateDirectory(ProjectsPath);
		}
	}

	public interface IKeyboardStateProvider
	{
		ulong GetKeyMask();
		bool IsKeyHeld(char key);
	}

	/// <summary>
	/// Lock-free atomic bitmask of held DLS keys (A-Z in bits 0..25, 0-9 in bits 26..35).
	/// </summary>
	public sealed class AtomicKeyboardState : IKeyboardStateProvider
	{
		long _mask;
		internal ref long NativeMask => ref _mask;

		public ulong GetKeyMask() => unchecked((ulong)Interlocked.Read(ref _mask));

		public void SetKeyMask(ulong mask) => Interlocked.Exchange(ref _mask, unchecked((long)mask));

		public void Clear() => SetKeyMask(0UL);

		public void SetKeyHeld(char key, bool held)
		{
			int bit = KeyCharToBitIndex(key);
			if (bit < 0) return;

			ulong bitMask = 1UL << bit;
			while (true)
			{
				long cur = Interlocked.Read(ref _mask);
				ulong ucur = unchecked((ulong)cur);
				ulong next = held ? (ucur | bitMask) : (ucur & ~bitMask);
				if (Interlocked.CompareExchange(ref _mask, unchecked((long)next), cur) == cur)
				{
					return;
				}
			}
		}

		public bool IsKeyHeld(char key)
		{
			int bit = KeyCharToBitIndex(key);
			if (bit < 0) return false;
			return (GetKeyMask() & (1UL << bit)) != 0;
		}

		public static int KeyCharToBitIndex(char key)
		{
			if (key >= 'a' && key <= 'z') key = (char)(key - 'a' + 'A');
			if (key >= 'A' && key <= 'Z') return key - 'A';
			if (key >= '0' && key <= '9') return 26 + (key - '0');
			return -1;
		}
	}

	public interface IRandomSource
	{
		int Next();
		int Next(int minValue, int maxValue);
		void NextBytes(Span<byte> buffer);
		long NextCallCount { get; }
		long NextBytesCallCount { get; }
	}

	public sealed class SystemRandomSource : IRandomSource
	{
		readonly Random _rng;
		long _nextCalls;
		long _nextBytesCalls;

		public SystemRandomSource()
		{
			_rng = new Random();
		}

		public SystemRandomSource(int seed)
		{
			_rng = new Random(seed);
		}

		public long NextCallCount => _nextCalls;
		public long NextBytesCallCount => _nextBytesCalls;

		public int Next()
		{
			_nextCalls++;
			return _rng.Next();
		}

		public int Next(int minValue, int maxValue)
		{
			_nextCalls++;
			return _rng.Next(minValue, maxValue);
		}

		public void NextBytes(Span<byte> buffer)
		{
			_nextBytesCalls++;
			_rng.NextBytes(buffer);
		}
	}

	/// <summary>
	/// Exact PCG32 formula from upstream DLS 2.1.6 Simulator.RandomBool().
	/// </summary>
	public struct Pcg32State
	{
		public uint State;
		public long RandomBoolCalls;

		public void Reseed(uint seed) => State = seed;

		public bool NextBool()
		{
			RandomBoolCalls++;
			State = State * 747796405u + 2891336453u;
			uint result = ((State >> (int)((State >> 28) + 4)) ^ State) * 277803737u;
			result = (result >> 22) ^ result;
			return result < uint.MaxValue / 2;
		}
	}
}
