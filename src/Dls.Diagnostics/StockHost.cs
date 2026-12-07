// Supplies only the Unity host services consumed by the unchanged simulator sources.
using DLS.Core.Persistence;
using DLS.Description;

namespace DLS.Game
{
	public sealed class ChipLibrary(CoreChipLibrary library)
	{
		public ChipDescription GetChipDescription(string name) => library.GetChipDescription(name);
	}

	public sealed class DevPinInstance(int id)
	{
		public readonly HostPin Pin = new(new PinAddress(id, id));
	}

	public sealed class HostPin(PinAddress address)
	{
		public PinAddress Address { get; } = address;
		public uint PlayerInputState;
		public uint State;
	}
}

namespace UnityEngine
{
	public enum KeyCode
	{
		A = 'a', B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z,
		Alpha0 = '0', Alpha1, Alpha2, Alpha3, Alpha4, Alpha5, Alpha6, Alpha7, Alpha8, Alpha9
	}
}

namespace Seb.Helpers
{
	internal static class InputHelper
	{
		internal static ulong KeyMask;
		public static bool AnyKeyOrMouseHeldThisFrame => KeyMask != 0;
		public static bool CtrlIsHeld => false;
		public static bool ShiftIsHeld => false;
		public static bool AltIsHeld => false;

		public static bool IsKeyHeld(UnityEngine.KeyCode key)
		{
			int bit = (int)key >= 'a' ? (int)key - 'a' : 26 + (int)key - '0';
			return (KeyMask & (1UL << bit)) != 0;
		}
	}

	internal static class Maths
	{
		// Match the operation order in the pinned Seb.Helpers.Maths source.
		public static float EaseQuadInOut(float t)
		{
			t = System.Math.Clamp(t, 0f, 1f);
			return 3 * (t * t) - 2 * (t * t * t);
		}

		public static float Lerp(float a, float b, float t) => a * (1 - t) + b * t;
	}
}
