using System;
using Microsoft.Xna.Framework;

namespace FargoGuide;

/// <summary>The book comes into view: the tongues and the panels slide out from under it. The very first time the reel of Reel.cs goes before.</summary>
internal static partial class Book
{
	/// <summary>Speed of the sliding in sixtieths of a second, and where it begins.</summary>
	private const float Unfolding = 42, Covering = .58f;
	/// <summary>Covering: only the book itself, 1: everything is in its place.</summary>
	private static float opening = 1;
	/// <summary>Where the open book lies. During the opening the origin is somewhere beside it.</summary>
	private static Vector2 home;

	private static float Smooth(float t) => (t = Math.Clamp(t, 0, 1)) * t * (3 - 2 * t);

	/// <summary>Something that slides out goes a little too far and comes back.</summary>
	private static float Slid(float from, float length)
	{
		float t = Math.Clamp((opening - from) / length, 0, 1) - 1;
		return 1 + 1.9f * t * t * t + .9f * t * t;
	}

	/// <summary>Draws something away from its place, in units of the book.</summary>
	private static void Away(float dx, float dy, Action draw)
	{
		var was = O;
		O += new Vector2(dx, dy) * K;
		draw();
		O = was;
	}
}
