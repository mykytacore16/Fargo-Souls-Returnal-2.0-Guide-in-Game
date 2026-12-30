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
			Img(Tex("Cross"), 944, 22, 20, 20, Color.White * .88f);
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
		if (Flat("Cross", 944, 22, 20, 20, FargoGuide.T("Close")))
			SetOpen(false);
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
