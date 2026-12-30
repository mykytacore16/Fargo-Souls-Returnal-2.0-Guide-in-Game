using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FargoGuide;

/// <summary>The shell of the book: cover, bookmarks, plates and arrows. All of it is made of large square dots, like the rest of the game, while the pages stay a notebook.</summary>
internal static partial class Book
{
	/// <summary>Pieces of the shell are drawn with sharp edges.</summary>
	internal static void Crisp(Action draw)
	{
		Sb.End();
		Sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, raster, null, Main.UIScaleMatrix);
		draw();
		Sb.End();
		Sb.Begin(SpriteSortMode.Deferred, null, null, null, raster, null, Main.UIScaleMatrix);
	}

	/// <summary>A piece of any size: its corners keep their dots, only the middle is stretched.</summary>
	/// <param name="e">Width of the edge in units of the book, one dot of the picture is one unit.</param>
	internal static void Nine(string name, float x, float y, float w, float h, Color c, int e = 12, bool mirror = false)
	{
		var t = Tex(name);
		if (w < 1 || h < 1)
			return;
		float ex = Math.Min(e, w / 2), ey = Math.Min(e, h / 2);
		int sx = (int)ex, sy = (int)ey;
		// borders between the parts lie on whole dots of the screen, so there are no seams
		Span<float> px = stackalloc float[] { Edge(x, O.X), Edge(x + ex, O.X), Edge(x + w - ex, O.X), Edge(x + w, O.X) }, py = stackalloc float[] { Edge(y, O.Y), Edge(y + ey, O.Y), Edge(y + h - ey, O.Y), Edge(y + h, O.Y) };
		Span<int> tx = stackalloc int[] { 0, sx, t.Width - sx, t.Width }, ty = stackalloc int[] { 0, sy, t.Height - sy, t.Height };
		for (int j = 0; j < 3; j++)
			for (int i = 0; i < 3; i++)
			{
				int k = mirror ? 2 - i : i;
				var src = new Rectangle(tx[k], ty[j], tx[k + 1] - tx[k], ty[j + 1] - ty[j]);
				float pw = px[i + 1] - px[i], ph = py[j + 1] - py[j];
				if (pw > 0 && ph > 0 && src.Width > 0 && src.Height > 0)
					Sb.Draw(t, new Vector2(px[i], py[j]), src, c * Alpha, 0, Vector2.Zero, new Vector2(pw / src.Width, ph / src.Height), mirror ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
			}
	}

	/// <summary>A tongue of stitched leather of any size. Its corners stay as they are and the middle is repeated, so the stitches are always equally long.</summary>
	/// <param name="name">Tab sticks out to the right, TabLong has a seam too, TabUp upwards, TabDown downwards, Pill is closed at both ends.</param>
	/// <param name="e">Size of a corner.</param>
	internal static void Tongue(string name, float x, float y, float w, float h, Color c, bool mirror = false, int e = 18)
	{
		var t = Tex(name);
		void Cut(List<(float at, int from, int size)> l, float full, int size)
		{
			l.Clear();
			float a = Math.Min(e, full / 2);
			l.Add((0, 0, (int)a));
			// whole pieces are laid from the free end, what is cut lies at the root, under the cover
			float p = a, room = full - 2 * a, first = room % (size - 2 * e);
			if (first > .01f)
			{
				int len = Math.Max(1, (int)MathF.Round(first));
				l.Add((p, size - e - len, len));
				p += first;
			}
			for (; p < full - a - .01f; p += size - 2 * e)
				l.Add((p, e, size - 2 * e));
			l.Add((full - a, size - (int)a, (int)a));
		}
		Cut(across, w, t.Width);
		Cut(along, h, t.Height);
		for (int j = 0; j < along.Count; j++)
		{
			float y0 = Edge(y + along[j].at, O.Y), y1 = Edge(j + 1 < along.Count ? y + along[j + 1].at : y + h, O.Y);
			for (int i = 0; i < across.Count; i++)
			{
				float a = across[i].at, b = i + 1 < across.Count ? across[i + 1].at : w, x0 = Edge(mirror ? x + w - b : x + a, O.X), x1 = Edge(mirror ? x + w - a : x + b, O.X);
				var src = new Rectangle(across[i].from, along[j].from, across[i].size, along[j].size);
				if (x1 > x0 && y1 > y0 && src.Width > 0 && src.Height > 0)
					Sb.Draw(t, new Vector2(x0, y0), src, c * Alpha, 0, Vector2.Zero, new Vector2((x1 - x0) / src.Width, (y1 - y0) / src.Height), mirror ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
			}
		}
	}
	private static readonly List<(float at, int from, int size)> across = new(), along = new();

	/// <summary>The tongue with its shadow; the open one has a golden rim.</summary>
	private static void Flap(string name, float x, float y, float w, float h, Color c, bool open, bool mirror = false)
	{
		float up = name == "TabUp" ? 1 : 0, down = name == "TabDown" ? 1 : 0, side = 1 - up - down;
		if (open && name == "Pill")
		{
			Tongue(name, x - 3, y - 3, w + 6, h + 6, new Color(255, 214, 92));
			open = false;
		}
		Tongue(name, x + 2, y + 3 - up * 3, w, h, Color.Black * .28f, mirror);
		if (open)
			Tongue(name, x - 3 * (1 - side) - (side > 0 && mirror ? 3 : 0), y - 3 * (1 - down), w + 3 * (2 - side), h + 3 * (1 + side), new Color(255, 214, 92), mirror);
		Tongue(name, x, y, w, h, c, mirror);
	}

	private static float Edge(float v, float origin) => MathF.Round((origin + v * K) * Main.UIScale) / Main.UIScale;

	/// <summary>A small picture of the shell in its own size, one dot is one unit.</summary>
	private static void Piece(string name, float cx, float cy, Color c, bool mirror = false)
	{
		var t = Tex(name);
		Sb.Draw(t, new Vector2(Edge(cx - t.Width / 2f, O.X), Edge(cy - t.Height / 2f, O.Y)), null, c * Alpha, 0, Vector2.Zero, K, mirror ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
	}

	private static readonly float[] lifted = new float[2];

	/// <summary>Arrow to the next or to the previous page.</summary>
	private static bool Turner(bool next, string tip)
	{
		float cx = next ? 938 : 62, cy = 545;
		bool on = In(cx - 32, cy - 24, 64, 48);
		ref float l = ref lifted[next ? 1 : 0];
		Glide(ref l, on ? 1 : 0, .25f);
		float go = (next ? 1 : -1) * l * 4;
		Crisp(() => Piece(on ? "TurnOn" : "Turn", cx + go, cy, Color.White, !next));
		if (on)
			HoverText = tip;
		return on && Clicked();
	}

	private static float closeY = -34;
	/// <summary>A small tongue above the book with a cross on it.</summary>
	private static void Closer()
	{
		const float x = 912, w = 50;
		bool on = In(x, -40, w, 44);
		Glide(ref closeY, on ? -42 : -35, .25f);
		Crisp(() =>
		{
			Flap("TabUp", x, closeY, w, 64, on ? new Color(255, 170, 170) : new Color(240, 150, 176), false);
			Img(Tex("Cross"), x + w / 2 - 10, closeY + 12, 20, 20, Color.White);
		});
		if (!on)
			return;
		HoverText = FargoGuide.T("Close");
		if (Clicked())
			SetOpen(false);
	}

	/// <summary>What stands at the foot of a spread.</summary>
	private readonly record struct Foot(bool Prev, bool Next, string Way, string Title);

	private static Foot FootNow()
	{
		string title = Title(Chapter, Card);
		return new Foot(Spread > 0 || Chapter >= 0 || Card != 0, Spread + 1 < Spreads || Card == 0 && Neighbour(1) >= 0,
			trail.Count > 0 ? FargoGuide.T("BackTo", Title(trail.Peek().chapter, trail.Peek().card)) : null,
			title + (Spreads > 1 ? $"  ·  {Spread + 1} / {Spreads}" : ""));
	}

	private static float WayWidth(string way, out float z) => Width(way, z = Math.Min(.86f, .86f * 380 / Math.Max(1, Width(way, .86f))));

	/// <summary>The same foot without any answer to the mouse, for a page that is in the air.</summary>
	private static void Footing(Foot f)
	{
		Crisp(() =>
		{
			if (f.Prev)
				Piece("Turn", 62, 545, Color.White, true);
			if (f.Next)
				Piece("Turn", 938, 545, Color.White);
		});
		if (f.Way != null)
		{
			float w = WayWidth(f.Way, out float z);
			Text(f.Way, 88, 535, z, Accent);
			Under(88, 554, w, Accent * .7f, 1.3f, 5);
		}
		Text(f.Title, 738 - Width(f.Title, .86f) / 2, 535, .86f, Faded);
	}

	private static void Footer()
	{
		var f = FootNow();
		if (turn < 1)
		{
			// the foot flies with the pages, but a quick reader may go on already
			if (f.Prev && In(30, 521, 64, 48) && Clicked())
				Turn(-1);
			else if (f.Next && In(906, 521, 64, 48) && Clicked())
				Turn(1);
			return;
		}
		if (f.Prev && Turner(false, FargoGuide.T(Card != 0 && Spread == 0 ? "Back" : "Prev")))
			Turn(-1);
		if (f.Next && Turner(true, FargoGuide.T("Next")))
			Turn(1);
		if (f.Way != null)
		{
			// the way back is always in sight
			float w = WayWidth(f.Way, out float z);
			bool on = In(84, 530, w + 8, 28);
			Text(f.Way, 88, 535, z, on ? Red : Accent);
			Under(88, 554, w, on ? Red : Accent * .7f, on ? 2 : 1.3f, 5);
			if (on)
			{
				HoverText = FargoGuide.T("Back");
				if (Clicked())
					Back();
			}
		}
		Text(f.Title, 738 - Width(f.Title, .86f) / 2, 535, .86f, Faded);
	}
}
