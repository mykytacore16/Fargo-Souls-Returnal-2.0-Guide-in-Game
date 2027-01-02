using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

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

	/// <summary>One square dot of the shell in units of the book. It always covers a whole number of dots of the screen: only then is the upper corner the exact mirror of the lower one.</summary>
	internal static float U => Dot / (K * Main.UIScale);
	private static int Dot => Math.Max(1, (int)MathF.Round(2 * K * Main.UIScale));
	/// <summary>The nearest place that begins on a whole dot of the screen. Everything that stands whole U away from it does so too.</summary>
	private static float Lay(float v, float origin) => (Edge(v, origin) - origin) / K;

	/// <summary>A tongue of soft leather of any size. Its corners stay as they are and the middle is repeated.</summary>
	/// <param name="name">Tab sticks out to the right, TabLong has a seam too, TabUp upwards, TabDown downwards, Pill is closed at both ends. Back and BackDown are the flaps that lie under them.</param>
	internal static void Tongue(string name, float x, float y, float w, float h, Color c, bool mirror = false)
	{
		var t = Tex(name);
		float ui = Main.UIScale;
		// Tab9 to Tab15 are low tongues: each is drawn for its own height, so its end is a half circle as well
		bool low = name.Length > 3 && char.IsDigit(name[3]);
		int d = Dot, corner = low ? (t.Height / 2 + 1) / 2 : name switch { "Back" or "BackDown" => 16, "TabLong" => 9, _ => 8 }, left = (int)MathF.Round((O.X + x * K) * ui), top = (int)MathF.Round((O.Y + y * K) * ui), wide = (int)MathF.Round((O.X + (x + w) * K) * ui) - left, high = (int)MathF.Round((O.Y + (y + h) * K) * ui) - top;
		if (wide < 2 || high < 2)
			return;
		// at, size: dots of the screen; from, dots: of the picture
		void Cut(List<(int at, int size, int from, int dots)> l, int full, int size, bool rootLast)
		{
			l.Clear();
			int e = Math.Min(corner * d, full / 2), tile = (size / 2 - 2 * corner) * d, room = full - 2 * e, cut = room % tile, p = e;
			l.Add((0, e, 0, Math.Max(1, e * 2 / d)));
			void Rest()
			{
				if (cut == 0)
					return;
				int n = Math.Max(1, (int)MathF.Round(cut * 2f / d));
				l.Add((p, cut, rootLast ? corner * 2 : size - corner * 2 - n, n));
				p += cut;
			}
			// whole pieces are laid from the free end, what is cut lies at the root, under the cover
			if (!rootLast)
				Rest();
			for (int i = room / tile; i > 0; i--, p += tile)
				l.Add((p, tile, corner * 2, size - corner * 4));
			if (rootLast)
				Rest();
			int k = Math.Max(1, (full - p) * 2 / d);
			l.Add((p, full - p, size - k, k));
		}
		Cut(across, wide, t.Width, false);
		if (low)
		{
			along.Clear();
			along.Add((0, high, 0, t.Height));
		}
		else
			Cut(along, high, t.Height, name == "TabUp");
		foreach (var (ay, sy, fy, ny) in along)
			foreach (var (ax, sx, fx, nx) in across)
			{
				int px = mirror ? left + wide - ax - sx : left + ax;
				Sb.Draw(t, new Vector2(px, top + ay) / ui, new Rectangle(fx, fy, nx, ny), c * Alpha, 0, Vector2.Zero, new Vector2(sx / (float)nx, sy / (float)ny) / ui, mirror ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
			}
	}
	private static readonly List<(int at, int size, int from, int dots)> across = new(), along = new();

	/// <summary>The tongue with its shadow; the open one has a golden rim.</summary>
	private static void Flap(string name, float x, float y, float w, float h, Color c, bool open, bool mirror = false)
	{
		float u = U;
		bool up = name == "TabUp", down = name == "TabDown", both = name == "Pill", side = !up && !down && !both;
		Tongue(name, x + u, up ? y : y + 1.5f * u, w, h, Color.Black * .28f, mirror);
		if (open)
		{
			float l = side && !mirror ? 0 : u, r = side && mirror ? 0 : u, t = down ? 0 : u, b = up ? 0 : u;
			Tongue(name, x - l, y - t, w + l + r, h + t + b, new Color(255, 214, 92), mirror);
		}
		Tongue(name, x, y, w, h, c, mirror);
	}

	private static float Edge(float v, float origin) => MathF.Round((origin + v * K) * Main.UIScale) / Main.UIScale;

	/// <summary>A plain strip of whole dots.</summary>
	private static void Strip(float x, float y, float w, float h, Color c)
	{
		float ui = Main.UIScale;
		Vector2 a = new(MathF.Round((O.X + x * K) * ui), MathF.Round((O.Y + y * K) * ui)), b = new(MathF.Round((O.X + (x + w) * K) * ui), MathF.Round((O.Y + (y + h) * K) * ui));
		Sb.Draw(TextureAssets.MagicPixel.Value, a / ui, new Rectangle(0, 0, 1, 1), c * Alpha, 0, Vector2.Zero, (b - a) / ui, SpriteEffects.None, 0);
	}

	/// <summary>A picture of the shell that stands with its lower right corner in a point, mirrored with its lower left one.</summary>
	private static void Corner(string name, float x, float y, bool mirror)
	{
		var t = Tex(name);
		float ui = Main.UIScale, s = Dot / 2f;
		var at = new Vector2(MathF.Round((O.X + x * K) * ui) - (mirror ? 0 : t.Width * s), MathF.Round((O.Y + y * K) * ui) - t.Height * s) / ui;
		Sb.Draw(t, at, null, Color.White * Alpha, 0, Vector2.Zero, s / ui, mirror ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
	}

	/// <summary>A small picture of the shell around a point, its left half is the exact mirror of the right one.</summary>
	private static void Piece(string name, float cx, float cy, Color c, bool mirror = false)
	{
		var t = Tex(name);
		float ui = Main.UIScale, s = Dot / 2f;
		var at = new Vector2(MathF.Round((O.X + cx * K) * ui - t.Width * s / 2), MathF.Round((O.Y + cy * K) * ui - t.Height * s / 2)) / ui;
		Sb.Draw(t, at, null, c * Alpha, 0, Vector2.Zero, s / ui, mirror ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
	}

	private static readonly float[] lifted = new float[2];

	/// <summary>Arrow to the next or to the previous page.</summary>
	private static bool Turner(bool next, string tip)
	{
		float cx = next ? 941 : 59, cy = 544;
		bool on = In(cx - 32, cy - 24, 64, 48);
		ref float l = ref lifted[next ? 1 : 0];
		Glide(ref l, on ? 1 : 0, .25f);
		float go = (next ? 1 : -1) * l * 4;
		Crisp(() => Piece(on ? "TurnOn" : "Turn", cx + go, cy, Color.White, !next));
		if (on)
			HoverText = tip;
		return on && Clicked();
	}

	private static float closeY = -44;
	/// <summary>A small tongue above the book with a cross on it.</summary>
	private static void Closer()
	{
		const float x = 906, w = 54;
		bool on = In(x, -48, w, 52);
		Glide(ref closeY, on ? -50 : -44, .25f);
		Crisp(() =>
		{
			Flap("TabUp", x, closeY, w, 66, on ? new Color(255, 170, 170) : new Color(240, 150, 176), false);
			Piece("Close", x + w / 2, closeY / 2 + 2.5f, Color.White);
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
		string title = Title(Chapter, Card) + (Card == 0 && Class != null && Chapter >= 0 && Chapter < GuideData.Handbook ? ", " + Guilds.Title(Class).ToLower() : Card == 0 && Chapter == Crafting.Chapter && Class != null ? ", " + Crafting.Name(Class).ToLower() : "");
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
				Piece("Turn", 59, 544, Color.White, true);
			if (f.Next)
				Piece("Turn", 941, 544, Color.White);
		});
		if (f.Way != null)
		{
			float w = WayWidth(f.Way, out float z);
			Text(f.Way, 91, 535, z, Accent);
			Under(91, 554, w, Accent * .7f, 1.3f, 5);
		}
		Named(f.Title);
	}

	/// <summary>The name of the page never reaches the arrow beside it.</summary>
	private static void Named(string title)
	{
		float z = Math.Min(.86f, .86f * 350 / Math.Max(1, Width(title, .86f)));
		Text(title, 738 - Width(title, z) / 2, 535 + (.86f - z) * 10, z, Faded);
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
			bool on = In(87, 530, w + 8, 28);
			Text(f.Way, 91, 535, z, on ? Red : Accent);
			Under(91, 554, w, on ? Red : Accent * .7f, on ? 2 : 1.3f, 5);
			if (on)
			{
				HoverText = FargoGuide.T("Back");
				if (Clicked())
					Back();
			}
		}
		Named(f.Title);
	}
}
