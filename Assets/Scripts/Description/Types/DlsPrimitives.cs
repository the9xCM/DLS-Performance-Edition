using System;
#if UNITY_5_3_OR_NEWER
using UnityEngine;
#endif

namespace DLS.Description
{
	public enum DlsFullScreenMode
	{
		ExclusiveFullScreen = 0,
		FullScreenWindow = 1,
		MaximizedWindow = 2,
		Windowed = 3
	}

	[Serializable]
	public struct DlsVector2 : IEquatable<DlsVector2>
	{
		public float x;
		public float y;

		public DlsVector2(float x, float y)
		{
			this.x = x;
			this.y = y;
		}

		public static DlsVector2 Zero => new DlsVector2(0f, 0f);
		public static DlsVector2 One => new DlsVector2(1f, 1f);

		public static DlsVector2 Max(DlsVector2 a, DlsVector2 b)
			=> new DlsVector2(Math.Max(a.x, b.x), Math.Max(a.y, b.y));

		public bool Equals(DlsVector2 other) => x == other.x && y == other.y;
		public override bool Equals(object obj) => obj is DlsVector2 other && Equals(other);

		public override int GetHashCode()
		{
			unchecked
			{
				return (x.GetHashCode() * 397) ^ y.GetHashCode();
			}
		}

		public override string ToString() => $"({x}, {y})";

#if UNITY_5_3_OR_NEWER
		public static implicit operator Vector2(DlsVector2 v) => new Vector2(v.x, v.y);
		public static implicit operator DlsVector2(Vector2 v) => new DlsVector2(v.x, v.y);
#endif
	}

	[Serializable]
	public struct DlsColor : IEquatable<DlsColor>
	{
		public float r;
		public float g;
		public float b;
		public float a;

		public DlsColor(float r, float g, float b, float a = 1f)
		{
			this.r = r;
			this.g = g;
			this.b = b;
			this.a = a;
		}

		public static DlsColor Clear => new DlsColor(0f, 0f, 0f, 0f);

		public static DlsColor FromHsv(float h, float s, float v)
		{
			if (s <= 0f) return new DlsColor(v, v, v, 1f);

			float hh = (h - (float)Math.Floor(h)) * 6f;
			int i = (int)hh;
			float ff = hh - i;
			float p = v * (1f - s);
			float q = v * (1f - (s * ff));
			float t = v * (1f - (s * (1f - ff)));

			return i switch
			{
				0 => new DlsColor(v, t, p, 1f),
				1 => new DlsColor(q, v, p, 1f),
				2 => new DlsColor(p, v, t, 1f),
				3 => new DlsColor(p, q, v, 1f),
				4 => new DlsColor(t, p, v, 1f),
				_ => new DlsColor(v, p, q, 1f)
			};
		}

		public bool Equals(DlsColor other) => r == other.r && g == other.g && b == other.b && a == other.a;
		public override bool Equals(object obj) => obj is DlsColor other && Equals(other);

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = r.GetHashCode();
				hash = (hash * 397) ^ g.GetHashCode();
				hash = (hash * 397) ^ b.GetHashCode();
				hash = (hash * 397) ^ a.GetHashCode();
				return hash;
			}
		}

		public override string ToString() => $"RGBA({r}, {g}, {b}, {a})";

#if UNITY_5_3_OR_NEWER
		public static implicit operator Color(DlsColor c) => new Color(c.r, c.g, c.b, c.a);
		public static implicit operator DlsColor(Color c) => new DlsColor(c.r, c.g, c.b, c.a);
#endif
	}
}
