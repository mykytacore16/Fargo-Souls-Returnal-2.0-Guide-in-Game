using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using ReLogic.Content;

namespace FargoGuide;

/// <summary>Hand drawn lines, arrows and circles, and the items and creatures that stand between them.</summary>
internal static partial class Book
{
	/// <summary>Tilt of the block that is drawn now and the point it turns around.</summary>
	internal static float Th;
	internal static Vector2 Pivot;
	/// <summary>Colour of the chapter: dark for lettering, light for paint.</summary>
	internal static Color Accent = Red, Paint = new(220, 150, 160);

	private static readonly List<Action> sharp = new(), after = new();

	/// <summary>Sprites are drawn after the ink of the page, in one pass with sharp pixels.</summary>
	internal static void Flush()
	{
		if (sharp.Count > 0)
		{
			Sb.End();
			Sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, raster, null, Main.UIScaleMatrix);
			foreach (var a in sharp)
				a();
			Sb.End();
			Sb.Begin(SpriteSortMode.Deferred, null, null, null, raster, null, Main.UIScaleMatrix);
			sharp.Clear();
		}
		foreach (var a in after)
			a();
		after.Clear();
	}

	private static RasterizerState raster;
	private static readonly RasterizerState window = new() { CullMode = CullMode.None, ScissorTestEnable = true };

	/// <summary>Everything drawn inside is cut exactly at the edges of the box, as behind a window.</summary>
	private static void Window(float x, float y, float w, float h, Action draw)
	{
		if (h < 1)
			return;
		Flush();
		var gd = Main.graphics.GraphicsDevice;
		var old = gd.ScissorRectangle;
		Vector2 a = P(x, y) * Main.UIScale, b = P(x + w, y + h) * Main.UIScale;
		Sb.End();
		gd.ScissorRectangle = Rectangle.Intersect(new Rectangle((int)a.X, (int)MathF.Round(a.Y), (int)(b.X - a.X), (int)(MathF.Round(b.Y) - MathF.Round(a.Y))), gd.Viewport.Bounds);
		raster = window;
		Sb.Begin(SpriteSortMode.Deferred, null, null, null, raster, null, Main.UIScaleMatrix);
		draw();
		Flush();
		Sb.End();
		raster = null;
		gd.ScissorRectangle = old;
		Sb.Begin(SpriteSortMode.Deferred, null, null, null, null, null, Main.UIScaleMatrix);
	}

	// ---------- lines ----------
	private static float Wave(float t, int seed) => MathF.Sin(t * 2.1f + seed * 1.7f) * .6f + MathF.Sin(t * 5.3f + seed * 3.1f) * .4f;

	/// <summary>A line through the points. The pressure of the pen changes along the way and depends on the seed.</summary>
	public static void Line(IReadOnlyList<Vector2> p, Color c, float w = 1.7f, int seed = 0, float shake = .7f)
	{
		var px = Tex("Pixel");
		float len = 0, total = 0;
		for (int i = 1; i < p.Count; i++)
			total += Vector2.Distance(p[i - 1], p[i]);
		if (total < 1)
			return;
		var last = p[0] + new Vector2(Wave(0, seed), Wave(0, seed + 5)) * shake;
		for (int i = 1; i < p.Count; i++)
		{
			float seg = Vector2.Distance(p[i - 1], p[i]);
			int n = Math.Max(1, (int)(seg / 6));
			for (int k = 1; k <= n; k++)
			{
				float at = len + seg * k / n, t = at / total;
				var q = Vector2.Lerp(p[i - 1], p[i], k / (float)n) + new Vector2(Wave(at * .06f, seed), Wave(at * .06f, seed + 5)) * shake;
				float ends = Math.Clamp(MathF.Min(t, 1 - t) * 9 + .45f, 0, 1), th = Math.Max(.7f, w * ends * (1 + .38f * Wave(at * .045f, seed + 9)));
				var a = P(last.X, last.Y);
				var d = P(q.X, q.Y) - a;
				Sb.Draw(px, a, null, c * Alpha, MathF.Atan2(d.Y, d.X), new Vector2(0, px.Height / 2f), new Vector2((d.Length() + .8f) / px.Width, th * K / px.Height), SpriteEffects.None, 0);
				last = q;
			}
			len += seg;
		}
	}

	/// <summary>Scribbled ring, a bit more than one turn.</summary>
	public static void Ring(float x, float y, float w, float h, Color c, float pen = 1.5f, int seed = 0, float turns = 1.12f)
	{
		var l = new List<Vector2>();
		int n = 30;
		for (int i = 0; i <= n; i++)
		{
			float a = seed * 1.3f + i / (float)n * MathHelper.TwoPi * turns, k = 1 + .05f * i / n * (seed % 2 == 0 ? 1 : -1) + .03f * MathF.Sin(a * 2 + seed);
			l.Add(new Vector2(x + w / 2 + MathF.Cos(a) * w / 2 * k, y + h / 2 + MathF.Sin(a) * h / 2 * k));
		}
		Line(l, c, pen, seed, 1);
	}

	/// <summary>Box drawn with four strokes that do not quite meet.</summary>
	public static void Frame(float x, float y, float w, float h, Color c, float pen = 1.5f, int seed = 0)
	{
		float o = 2 + seed % 3;
		Line(new[] { new Vector2(x - o, y + 1), new Vector2(x + w + 1, y - 1) }, c, pen, seed);
		Line(new[] { new Vector2(x + w, y - o), new Vector2(x + w - 1, y + h + 2) }, c, pen, seed + 1);
		Line(new[] { new Vector2(x + w + o, y + h), new Vector2(x - 1, y + h + 1) }, c, pen, seed + 2);
		Line(new[] { new Vector2(x, y + h + o), new Vector2(x + 1, y - 1) }, c, pen, seed + 3);
	}

	/// <summary>One or two strokes under a word.</summary>
	public static void Under(float x, float y, float w, Color c, float pen = 1.7f, int seed = 0)
	{
		Line(new[] { new Vector2(x - 3, y + 1), new Vector2(x + w * .5f, y + (seed % 3 - 1)), new Vector2(x + w + 4, y - 1) }, c, pen, seed);
		if (seed % 3 != 1)
			Line(new[] { new Vector2(x + w * .08f, y + 4.5f), new Vector2(x + w * (.7f + seed % 4 * .07f), y + 3.5f) }, c, pen * .75f, seed + 4);
	}

	/// <summary>Uneven strokes of shade, for example under an object.</summary>
	public static void Shade(float x, float y, float w, float h, Color c, int seed = 0)
	{
		int n = (int)(w / 7);
		for (int i = 0; i < n; i++)
		{
			float q = x + i * 7 + 3 * Wave(i, seed), l = h * (.65f + .35f * Wave(i * .7f, seed + 2));
			Line(new[] { new Vector2(q + l * .55f, y + h / 2 - l / 2), new Vector2(q, y + h / 2 + l / 2) }, c, 1.1f, seed + i, .3f);
		}
	}

	/// <summary>Watercolour stain in the colour of the chapter.</summary>
	public static void Blot(float x, float y, float w, float h, int seed, float a = .30f) => Img(Tex("Blot" + seed % 3), x, y, w, h, Paint * a, null, seed % 2 == 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally);

	// ---------- items ----------
	/// <summary>Scale at which the visible part of the sprite looks as large as that of every other thing in a box of this size.</summary>
	private static float Even(Rectangle r, float box)
	{
		// a thin sword may be a little longer than a round shield is wide
		float big = Math.Max(r.Width, r.Height), mean = MathF.Sqrt(r.Width * (float)r.Height);
		return Math.Min(box * .92f / (big * .55f + mean * .45f), box / big);
	}

	/// <summary>A dot of the picture is two by two of its points. With steps of a half every dot covers a whole number of dots of the screen, so all of them are equal.</summary>
	private static float Even(float sc)
	{
		if (sc < 1)
			return sc;
		float near = MathF.Round(sc * 2) / 2;
		return near <= sc * 1.13f ? near : MathF.Floor(sc * 2) / 2;
	}

	/// <summary>Helmet, mail and greaves belong together, so their dots are always of one size, as on the character: boots stay smaller than a mail.</summary>
	private static bool Worn(Item i) => !i.accessory && (i.headSlot > 0 || i.bodySlot > 0 || i.legSlot > 0);
	private static float Suit(Rectangle r, float box) => Math.Min(box * .94f / 32, box / Math.Max(r.Width, r.Height));
	/// <summary>One size of the dots for the pieces of a set, also when one of them is unusually large.</summary>
	public static float Suit(IEnumerable<int> parts, float box) => parts.Where(t => t > 0).Select(t => Suit(Measure.Shape(t), box)).DefaultIfEmpty(1).Min();

	private static bool Long(Rectangle r) => r.Width > r.Height * 1.6f;
	/// <summary>Width of the place for a thing: a rifle in a square would be a thin small line, so it gets a wider one.</summary>
	/// <param name="most">How many times wider at most.</param>
	public static float Wide(int type, float box, float most = 1.75f) => type > 0 && Measure.Shape(type) is var r && Long(r) ? box * Math.Clamp(MathF.Sqrt(r.Width / (float)r.Height), 1, most) : box;

	/// <summary>The item itself without any frame: tooltip on hover, left click opens Recipe Browser, right click opens the card.</summary>
	public static void Thing(IReadOnlyList<int> types, float x, float y, float w, float h, int stack = 1, string note = null, bool tick = true, float max = 4, bool sit = false, float same = 0, string first = null)
	{
		int type = types.Count == 1 ? types[0] : types[(int)(Main.GlobalTimeWrappedHourly / 1.3f) % types.Count];
		if (type <= 0 || !ContentSamples.ItemsByType.TryGetValue(type, out var item))
			return;
		var t = Measure.Ready(TextureAssets.Item[type]);
		var src = Main.itemAnimations[type]?.GetFrame(t) ?? t.Frame();
		var ink = Measure.Item(type, t, src);
		// all things take up the same place on the page, however large their sprites are
		float px = K * Main.UIScale, sc = (same > 0 ? same : Worn(item) ? Suit(ink, Math.Min(w, h)) : Long(ink) && w > h * 1.2f ? Math.Min(w / ink.Width, h / ink.Height) : Even(ink, Math.Min(w, h))) * px;
		sc = Even(sc) / px;
		float tw = ink.Width * sc, th = ink.Height * sc, cx = x + w / 2, cy = sit ? y + h - th / 2 : y + h / 2;
		bool on = In(x, y, w, h);
		if (on || RecipeType == type)
			Ring(cx - Math.Max(tw, 26) * .72f, cy - Math.Max(th, 26) * .70f, Math.Max(tw, 26) * 1.44f, Math.Max(th, 26) * 1.40f, on ? new Color(214, 48, 88) : new Color(30, 150, 128), 2.2f, type);
		var at = P(cx, cy) - new Vector2(ink.X + ink.Width / 2f, ink.Y + ink.Height / 2f) * sc * K;
		at = new Vector2(MathF.Round(at.X * Main.UIScale), MathF.Round(at.Y * Main.UIScale)) / Main.UIScale;
		float a = Alpha;
		sharp.Add(() =>
		{
			Sb.Draw(t, at + new Vector2(1.6f, 2.4f) * K, src, Color.Black * .20f * a, 0, Vector2.Zero, sc * K, SpriteEffects.None, 0);
			Sb.Draw(t, at, src, Solid(item.GetAlpha(Color.White)) * a, 0, Vector2.Zero, sc * K, SpriteEffects.None, 0);
			if (item.color != default)
				Sb.Draw(t, at, src, item.GetColor(Color.White) * a, 0, Vector2.Zero, sc * K, SpriteEffects.None, 0);
		});
		if (stack > 1)
		{
			int have = types.Sum(Owned);
			var p = P(cx + tw / 2 - 5, cy + th / 2 - 12);
			after.Add(() => Utils.DrawBorderStringFourWay(Sb, Font, stack.ToString(), p.X, p.Y, (have >= stack ? new Color(170, 245, 160) : Color.White) * a, new Color(40, 20, 16) * a, Vector2.Zero, .80f * K));
		}
		if (tick)
			Tick(types, first != null, cx + Math.Min(w, Math.Max(tw, 24)) / 2 - 7, cy - Math.Min(h, Math.Max(th, 24)) / 2 - 8);
		if (on)
			Point(type, note, types.Count, first);
	}

	public static void Thing(int type, float x, float y, float w, float h, int stack = 1, string note = null, bool tick = true, float max = 4, bool sit = false, float same = 0, string first = null) => Thing(new[] { type }, x, y, w, h, stack, note, tick, max, sit, same, first);

	/// <summary>Ghostly things glow in the dark of the bag, on pale paper they would be a white spot.</summary>
	private static Color Solid(Color c) => c.A < 190 && c.R + c.G + c.B > 500 ? new Color(c.R, c.G, c.B, (byte)230) : c;

	/// <summary>A sign with its ring around a point, in whole dots of the screen.</summary>
	internal static void Medal(string name, float cx, float cy, Color c)
	{
		var t = Tex(name);
		float ui = Main.UIScale, s = Math.Max(1, MathF.Round(1.45f * K * ui)) / 2;
		var at = P(cx, cy) * ui - t.Size() * s / 2;
		Sb.Draw(t, new Vector2(MathF.Round(at.X), MathF.Round(at.Y)) / ui, null, c * Alpha, 0, Vector2.Zero, s / ui, SpriteEffects.None, 0);
	}

	/// <summary>Green tick: you have it. Golden tick: you had it. Hammer: everything for it is in your bags. Question mark: an event or a boss comes first.</summary>
	private static void Tick(IReadOnlyList<int> types, bool ask, float x, float y)
	{
		var g = Collected.State(types);
		if (g == Got.No && !ask)
			return;
		float a = Alpha, th = Th;
		var pv = Pivot;
		after.Add(() =>
		{
			(float a0, float t0, Vector2 p0) = (Alpha, Th, Pivot);
			(Alpha, Th, Pivot) = (a, th, pv);
			if (g == Got.Craftable)
				Medal("Hammer", x + 10, y + 9, Color.White);
			else if (g == Got.No)
				Medal("Ask", x + 9, y + 9, Color.White);
			else
				Medal("Done", x + 11, y + 9, g == Got.Now ? Color.White : new Color(255, 206, 96));
			(Alpha, Th, Pivot) = (a0, t0, p0);
		});
	}

	// ---------- creatures ----------

	/// <summary>Sheets with several columns: the narrowest cut that still holds the creature and goes only through empty pixels.</summary>
	private static Rectangle Columns(int npc, Texture2D t, Rectangle one)
	{
		// the ship of the pirates is one whole picture
		if (npc == NPCID.PirateShip || !ContentSamples.NpcsByNetId.TryGetValue(npc, out var s) || one.Width < s.width * 1.7f || one.Width * one.Height > 4000000)
			return one;
		var px = new Color[one.Width * one.Height];
		t.GetData(0, one, px, 0, px.Length);
		bool Empty(int x)
		{
			for (int y = 0; y < one.Height; y++)
				if (px[y * one.Width + x].A > 0)
					return false;
			return true;
		}
		for (int n = 10; n > 1; n--)
		{
			int w = one.Width / n;
			if (one.Width % n != 0 || w < s.width * .7f)
				continue;
			if (Enumerable.Range(1, n - 1).All(i => Enumerable.Range(-3, 6).Any(d => Empty(i * w + d))))
				return new Rectangle(one.X, one.Y, w, one.Height);
		}
		return one;
	}

	/// <summary>Creatures that the mod draws in a way of its own: their first step is almost empty, so they stand still in the fullest one.</summary>
	private static readonly HashSet<int> stiff = new();
	private static Rectangle Fullest(int npc, Texture2D t, Rectangle one)
	{
		int All(Rectangle f)
		{
			var px = new Color[f.Width * f.Height];
			t.GetData(0, f, px, 0, px.Length);
			return px.Count(c => c.A > 40);
		}
		int now = All(one);
		if (now * 5 > one.Width * one.Height)
			return one;
		var l = Enumerable.Range(0, Math.Min(40, t.Height / one.Height)).Select(i => new Rectangle(one.X, i * one.Height, one.Width, one.Height)).Select(f => (f, n: All(f))).OrderByDescending(q => q.n).First();
		if (l.n < now * 3)
			return one;
		stiff.Add(npc);
		return l.f;
	}

	private static Rectangle MobFrame(int npc, Texture2D t)
	{
		var one = new Rectangle(0, 0, t.Width, t.Height / Math.Max(1, Main.npcFrameCount[Kin(npc)]));
		if (npc is NPCID.DD2DarkMageT1 or NPCID.DD2DarkMageT3) one = new Rectangle(0, 0, t.Width / 5, t.Height / 9);
		else if (npc is NPCID.DD2OgreT2 or NPCID.DD2OgreT3) one = new Rectangle(0, 0, t.Width / 5, t.Height / 10);
		else if (npc >= NPCID.Count)
			try
			{
				// mods may use sheets with several columns, the creature itself knows its frame
				var n = new NPC();
				n.SetDefaults(npc);
				n.IsABestiaryIconDummy = true;
				n.FindFrame();
				if (n.frame.Width > 4 && n.frame.Height > 4 && t.Bounds.Contains(n.frame))
					one = n.frame;
				one = Fullest(npc, t, one);
			}
			catch { }
		if (npc is not (NPCID.DD2DarkMageT1 or NPCID.DD2DarkMageT3 or NPCID.DD2OgreT2 or NPCID.DD2OgreT3))
		{
			var cut = Columns(npc, t, one);
			// wings may take all the width: when the cut piece is empty, the whole frame is right
			if (cut != one)
			{
				var px = new Color[cut.Width * cut.Height];
				t.GetData(0, cut, px, 0, px.Length);
				if (px.Count(c => c.A > 60) >= 14)
					one = cut;
			}
			// a faeling is only a spark in a glow, its star is what the eye sees
			if (npc == NPCID.Shimmerfly)
				one = new Rectangle(t.Width / 4 * 3, t.Height / 5, t.Width / 4, t.Height / 5);
		}
		return one;
	}

	/// <summary>Original picture without any smoothing: every pixel of it covers the same number of pixels on the screen.</summary>
	public static void Pixels(Texture2D t, Rectangle? part, float cx, float cy, float w, float h, float max = 99, Color? c = null, bool shade = true)
	{
		var src = part ?? t.Bounds;
		float px = K * Main.UIScale, sc = Math.Min(Math.Min(w / src.Width, h / src.Height), max) * px;
		sc = (sc >= 1 ? MathF.Floor(sc * 4 + .02f) / 4 : sc) / px;
		var at = P(cx, cy);
		float a = Alpha;
		sharp.Add(() =>
		{
			if (shade)
				Sb.Draw(t, at + new Vector2(1.4f, 2f) * K, src, Color.Black * .22f * a, 0, src.Size() / 2, sc * K, 0, 0);
			Sb.Draw(t, at, src, (c ?? Color.White) * a, 0, src.Size() / 2, sc * K, 0, 0);
		});
	}

	/// <summary>Picture without smoothing that fills the box exactly, its edges are cut to keep the proportions.</summary>
	public static void Fill(Texture2D t, float x, float y, float w, float h, Color c)
	{
		float k = Math.Max(w / t.Width, h / t.Height), sw = w / k, sh = h / k;
		var src = new Rectangle((int)((t.Width - sw) / 2), (int)((t.Height - sh) / 2), (int)sw, (int)sh);
		var at = P(x, y);
		float a = Alpha;
		sharp.Add(() => Sb.Draw(t, at, src, c * a, 0, Vector2.Zero, new Vector2(w * K / src.Width, h * K / src.Height), 0, 0));
	}

	/// <summary>Small sign of a place from the bestiary.</summary>
	public static void Sign(Point frame, float cx, float cy, float size)
	{
		var t = Main.Assets.Request<Texture2D>("Images/UI/Bestiary/Icon_Tags_Shadow", AssetRequestMode.ImmediateLoad).Value;
		Pixels(t, t.Frame(16, 5, frame.X, frame.Y), cx, cy, size, size, 2, null, false);
	}

	/// <summary>Ink that has to lie on top of the sprites, for example sizes on a plan.</summary>
	public static void Over(Action draw)
	{
		float a = Alpha;
		after.Add(() =>
		{
			float old = Alpha;
			Alpha = a;
			draw();
			Alpha = old;
		});
	}

	/// <summary>One block of the game, or a wall when the number is negative.</summary>
	public static void Cell(int tile, int fx, int fy, float x, float y, float size)
	{
		Texture2D t;
		if (tile >= 0)
		{
			Main.instance.LoadTiles(tile);
			t = TextureAssets.Tile[tile].Value;
		}
		else
		{
			Main.instance.LoadWall(-tile);
			t = TextureAssets.Wall[-tile].Value;
		}
		var at = P(x, y);
		at = new Vector2(MathF.Round(at.X * Main.UIScale), MathF.Round(at.Y * Main.UIScale)) / Main.UIScale;
		float a = Alpha;
		// walls are drawn first, right away, so that everything else stands in front of them
		sharp.Add(() => Sb.Draw(t, at, new Rectangle(fx + (tile < 0 ? 8 : 0), fy + (tile < 0 ? 8 : 0), 16, 16), Color.White * a, 0, Vector2.Zero, size * K / 16, 0, 0));
	}

	/// <summary>Furniture, a statue or a trap as it stands in the world. False when only the picture of the item can be shown.</summary>
	/// <param name="foot">Lower edge of the place, the thing stands on it.</param>
	public static bool Placed(int item, float x, float foot, float w, float cell, bool flip = false)
	{
		var it = ContentSamples.ItemsByType[item];
		int tile = it.createTile;
		if (tile < 0 || tile == TileID.Torches || !Main.tileFrameImportant[tile] || Terraria.ObjectData.TileObjectData.GetTileData(tile, it.placeStyle) is not { } o)
			return false;
		Main.instance.LoadTiles(tile);
		var t = TextureAssets.Tile[tile].Value;
		// the same way to the picture as the game goes when it shows where the thing will stand
		int style = o.CalculatePlacementStyle(it.placeStyle, 0, 0), line = 0;
		if (o.StyleWrapLimit > 0)
		{
			line = style / o.StyleWrapLimit * o.StyleLineSkip;
			style %= o.StyleWrapLimit;
		}
		int fx = o.CoordinateFullWidth * (o.StyleHorizontal ? style : line), fy = o.CoordinateFullHeight * (o.StyleHorizontal ? line : style);
		float left = x + (w - o.Width * cell) / 2, top = foot - o.Height * cell, a = Alpha;
		int dy = 0;
		for (int j = 0; j < o.Height; j++)
		{
			int high = o.CoordinateHeights[j];
			for (int i = 0; i < o.Width; i++)
			{
				var src = new Rectangle(fx + (flip ? o.Width - 1 - i : i) * (o.CoordinateWidth + o.CoordinatePadding), fy + dy, o.CoordinateWidth, Math.Min(16, high));
				if (src.Right > t.Width || src.Bottom > t.Height)
					return j > 0 || i > 0;
				var at = P(left + i * cell, top + j * cell);
				at = new Vector2(MathF.Round(at.X * Main.UIScale), MathF.Round(at.Y * Main.UIScale)) / Main.UIScale;
				sharp.Add(() => Sb.Draw(t, at, src, Color.White * a, 0, Vector2.Zero, new Vector2(cell * K / src.Width, cell * K / 16), flip ? SpriteEffects.FlipHorizontally : 0, 0));
			}
			dy += high + o.CoordinatePadding;
		}
		return true;
	}

	/// <summary>Nearest scale, in units of the book, at which a pixel of a picture is a whole number of screen pixels.</summary>
	public static float Whole(float scale)
	{
		float px = K * Main.UIScale;
		return Math.Max(1, MathF.Floor(scale * px * 2 + .1f) / 2) / px;
	}

	/// <summary>Size or place in units of the book that is a whole number of pixels of the screen.</summary>
	public static float Snap(float v, bool down = false) => (down ? MathF.Floor(v * K * Main.UIScale + .01f) : MathF.Round(v * K * Main.UIScale)) / (K * Main.UIScale);

	private static Player doll;
	/// <summary>Some other mod did not let the character be drawn, the page then shows Leonardo's figure.</summary>
	public static bool HeroBroken { get; private set; }

	/// <summary>The player's character as the game draws it: hair, skin and plain clothes, no armor, accessories or dyes.</summary>
	public static void Hero(float cx, float feet, float scale, int[] armor = null)
	{
		var at = P(cx, feet);
		float s = Whole(scale) * K, a = Alpha;
		sharp.Add(() =>
		{
			var me = Main.LocalPlayer;
			bool menu = Main.gameMenu;
			try
			{
				doll ??= new Player();
				doll.skinVariant = me.skinVariant;
				doll.hair = me.hair;
				doll.hairColor = me.hairColor;
				doll.skinColor = me.skinColor;
				doll.eyeColor = me.eyeColor;
				doll.shirtColor = me.shirtColor;
				doll.underShirtColor = me.underShirtColor;
				doll.pantsColor = me.pantsColor;
				doll.shoeColor = me.shoeColor;
				doll.direction = 1;
				for (int i = 0; i < 3; i++)
					doll.armor[i] = armor != null && armor[i] > 0 ? ContentSamples.ItemsByType[armor[i]] : new Item();
				// in the menu mode the game draws characters in full light, wherever the player stands
				Main.gameMenu = true;
				doll.ResetEffects();
				doll.PlayerFrame();
				Main.instance.LoadHair(doll.hair);
				// characters are drawn past the sprite batch, so sharp pixels have to be set on the device right away
				Sb.End();
				Sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.PointClamp, null, null, null, Main.UIScaleMatrix);
				Main.graphics.GraphicsDevice.SamplerStates[0] = SamplerState.PointClamp;
				Main.PlayerRenderer.DrawPlayer(Main.Camera, doll, at - new Vector2(doll.width / 2f, doll.height) + Main.screenPosition, 0, Vector2.Zero, 1 - a, s);
			}
			catch (Exception e)
			{
				HeroBroken = true;
				ModContent.GetInstance<FargoGuide>().Logger.Warn("The character cannot be drawn in the book", e);
			}
			finally
			{
				Main.gameMenu = menu;
				Sb.End();
				Sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null, null, Main.UIScaleMatrix);
			}
		});
	}

	/// <summary>Item: the icon is a thing that moves in the inventory, so it moves here too.</summary>
	private static readonly Dictionary<string, (Texture2D t, Rectangle? r, int item)> symbols = new();

	/// <summary>Finds the icon in advance.</summary>
	private static void Symbol(string k)
	{
		if (!symbols.ContainsKey(k))
			symbols[k] = Original(k);
	}

	/// <summary>Icon of a chapter or a class: the original one from the game.</summary>
	public static void Symbol(string k, float cx, float cy, float size, Color? c = null)
	{
		if (!symbols.TryGetValue(k, out var s))
			symbols[k] = s = Original(k);
		if (k == "menu_hard")
			Souls(cx, cy, size, c);
		else if (s.item > 0)
			Alive(s.item, cx, cy, size, c);
		// own icons are made to the size of a tab, so their dots stay whole
		else if (s.t != null)
		{
			if (k.StartsWith("g_"))
				Pixels(s.t, s.r, cx, cy, size, size * .86f, 1.9f, c);
			else
				Pixels(s.t, Body(k, s.t, s.r ?? s.t.Bounds, size, out float w, out float h), cx, cy, w, h, 1.9f, c);
		}
	}

	private static readonly Dictionary<string, (Rectangle ink, int dots)> iconInk = new();
	/// <summary>Heads with wide horns or an empty edge must not look smaller than the others: every icon covers about the same area, it may only be a little wider or higher.</summary>
	private static Rectangle Body(string k, Texture2D t, Rectangle src, float size, out float w, out float h)
	{
		if (!iconInk.TryGetValue(k, out var b))
		{
			var px = new Color[src.Width * src.Height];
			t.GetData(0, src, px, 0, px.Length);
			int x0 = src.Width, y0 = src.Height, x1 = -1, y1 = -1, n = 0;
			for (int i = 0; i < px.Length; i++)
				if (px[i].A > 60)
				{
					int x = i % src.Width, y = i / src.Width;
					(x0, y0, x1, y1, n) = (Math.Min(x0, x), Math.Min(y0, y), Math.Max(x1, x), Math.Max(y1, y), n + 1);
				}
			iconInk[k] = b = n == 0 ? (src, src.Width * src.Height) : (new Rectangle(src.X + x0, src.Y + y0, x1 - x0 + 1, y1 - y0 + 1), n);
		}
		float s = Math.Min(size * .90f / MathF.Sqrt(b.dots), Math.Min(size * 1.34f / b.ink.Width, size * 1.14f / b.ink.Height));
		// the nearest step, not the next smaller one
		float dot = K * Main.UIScale;
		s = MathF.Max(1, MathF.Round(s * dot * 4)) / 4 / dot + .0005f;
		(w, h) = (b.ink.Width * s, b.ink.Height * s);
		return b.ink;
	}

	/// <summary>The souls of light and night run after each other like yin and yang, each one glitters as it does in the game. One round takes five seconds.</summary>
	private static void Souls(float cx, float cy, float size, Color? c)
	{
		const float half = 11, way = 9;
		float ui = Main.UIScale, sc = Math.Max(2, MathF.Floor(size * K * ui * 1.15f / (2 * (half + way)) * 4 + .02f)) / 4, a = Alpha, turn = Main.GlobalTimeWrappedHourly / 5 % 1 * MathHelper.TwoPi;
		var o = P(cx, cy) * ui;
		var pix = Tex("Pixel");
		sharp.Add(() =>
		{
			Vector2 On(float r, float angle) => o + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * r * sc;
			void Tail(float angle, Color near, Color far)
			{
				// it lies on the outer edge of the circle and gets thinner away from its soul
				for (int i = 7; i >= 0; i--)
				{
					float w = MathF.Max(1, MathF.Round((4.4f - i * .36f) * sc));
					var at = On(way + 4, angle - .85f - .19f * i) - new Vector2(w / 2);
					at = new Vector2(MathF.Round(at.X), MathF.Round(at.Y)) / ui;
					Sb.Draw(pix, at, null, (c ?? Color.Lerp(near, far, i / 7f)) * a, 0, Vector2.Zero, new Vector2(w / pix.Width, w / pix.Height) / ui, SpriteEffects.None, 0);
				}
			}
			void Soul(int item, float angle)
			{
				var t = TextureAssets.Item[item].Value;
				var src = Main.itemAnimations[item]?.GetFrame(t) ?? t.Bounds;
				var ink = Measure.Item(item, t, src);
				var at = On(way, angle) - new Vector2(ink.X + ink.Width / 2f, ink.Y + ink.Height / 2f) * sc;
				at = new Vector2(MathF.Round(at.X), MathF.Round(at.Y)) / ui;
				if (c == null)
					Sb.Draw(t, at + new Vector2(1.4f, 2f) * K, src, Color.Black * .22f * a, 0, Vector2.Zero, sc / ui, SpriteEffects.None, 0);
				Sb.Draw(t, at, src, (c ?? Color.White) * a, 0, Vector2.Zero, sc / ui, SpriteEffects.None, 0);
			}
			Tail(turn + MathHelper.Pi, new Color(123, 29, 220), new Color(63, 0, 123));
			Tail(turn, new Color(220, 29, 183), new Color(123, 0, 78));
			Soul(ItemID.SoulofNight, turn + MathHelper.Pi);
			Soul(ItemID.SoulofLight, turn);
		});
	}

	/// <summary>A thing in its present step of the animation. It keeps its size and its place, only the sparks around it reach further.</summary>
	private static void Alive(int item, float cx, float cy, float size, Color? c)
	{
		var t = TextureAssets.Item[item].Value;
		var src = Main.itemAnimations[item].GetFrame(t);
		var ink = Measure.Item(item, t, src);
		float px = K * Main.UIScale, sc = Math.Min(size / Math.Max(ink.Width, ink.Height), 1.9f) * px;
		sc = (sc >= 1 ? MathF.Floor(sc * 4 + .02f) / 4 : sc) / px;
		var at = P(cx, cy) - new Vector2(ink.X + ink.Width / 2f, ink.Y + ink.Height / 2f) * sc * K;
		at = new Vector2(MathF.Round(at.X * Main.UIScale), MathF.Round(at.Y * Main.UIScale)) / Main.UIScale;
		float a = Alpha;
		sharp.Add(() =>
		{
			Sb.Draw(t, at + new Vector2(1.4f, 2f) * K, src, Color.Black * .22f * a, 0, Vector2.Zero, sc * K, SpriteEffects.None, 0);
			Sb.Draw(t, at, src, (c ?? Color.White) * a, 0, Vector2.Zero, sc * K, SpriteEffects.None, 0);
		});
	}

	private static (Texture2D, Rectangle?, int) Original(string k)
	{
		static (Texture2D, Rectangle?, int) It(int id)
		{
			if (id <= 0)
				id = ItemID.Book;
			Main.instance.LoadItem(id);
			var t = TextureAssets.Item[id].Value;
			return (t, Main.itemAnimations[id]?.GetFrame(t), Main.itemAnimations[id] != null ? id : 0);
		}
		static (Texture2D, Rectangle?, int) Ex(int i)
		{
			return (Main.Assets.Request<Texture2D>("Images/Extra_" + i, AssetRequestMode.ImmediateLoad).Value, null, 0);
		}
		static (Texture2D, Rectangle?, int) List(string name, int item)
		{
			return ModLoader.HasMod("BossChecklist") && ModContent.RequestIfExists<Texture2D>("BossChecklist/Resources/BossTextures/" + name, out var a, AssetRequestMode.ImmediateLoad) ? (a.Value, null, 0) : It(item);
		}
		switch (k)
		{
			// the emblems stand for the classes on the wiki too
			case "contents": return It(ItemID.Book);
			case "creatures": return It(ItemID.Bunny);
			case "lore": return It(ItemID.WorldGlobe);
			case "all": return It(ItemID.AvengerEmblem);
			case "shelf_now": return It(ItemID.IronHammer);
			case "shelf_ench": return It(GuideData.Item("FargowiltasSouls/WizardEnchant"));
			case "shelf_acc": return It(ItemID.LuckyHorseshoe);
			case "shelf_arms": return It(ItemID.Muramasa);
			case "shelf_armor": return It(ItemID.MoltenHelmet);
			case "shelf_tools": return It(ItemID.GrapplingHook);
			case "shelf_brew": return It(ItemID.HealingPotion);
			case "pack_craft": return It(ItemID.TinkerersWorkshop);
			case "pack_gear": return It(ItemID.AnkhShield);
			case "pack_home": return It(ItemID.TeleportationPylonPurity);
			case "pack_money": return It(ItemID.GoldChest);
			case "pack_world": return It(ItemID.PirateMap);
			case "melee": return It(ItemID.WarriorEmblem);
			case "ranged": return It(ItemID.RangerEmblem);
			case "magic": return It(ItemID.SorcererEmblem);
			case "summon": return It(ItemID.SummonerEmblem);
			case "start": return It(ItemID.Acorn);
			case "menu_pre": return It(ItemID.GuideVoodooDoll);
			case "menu_hard":
				It(ItemID.SoulofNight);
				return It(ItemID.SoulofLight);
			case "menu_final": return It(ItemID.LunarBar);
			case "menu_souls": return It(GuideData.Item("FargowiltasSouls/UniverseSoul"));
			case "menu_forces": return It(GuideData.Item("FargowiltasSouls/TerraForce"));
			case "hm": return It(ItemID.Pwnhammer);
			case "g_shop": return It(ItemID.DiscountCard);
			case "g_craft": return It(ItemID.TinkerersWorkshop);
			case "g_money": return It(ItemID.PiggyBank);
			case "g_fight": return It(ItemID.AngelWings);
			case "champ": return It(GuideData.Item("FargowiltasSouls/SigilOfChampions"));
			case "ev_blood": return List("EventBloodMoon_Head", ItemID.BloodMoonStarter);
			case "ev_eclipse": return List("EventSolarEclipse_Head", ItemID.SolarTablet);
			case "ev_slime": return It(ItemID.SlimeCrown);
			case "ev_goblin": return Ex(9);
			case "ev_legion": return Ex(7);
			case "ev_pirate": return Ex(11);
			case "ev_martian": return Ex(10);
			case "ev_pumpkin": return Ex(12);
			case "ev_frost": return Ex(8);
			case "ev_ooa": return Ex(79);
			case "ev_lunar": return (TextureAssets.NpcHeadBoss[28].Value, null, 0);
		}
		if (Guilds.Get(k) is { } guild)
			return It(guild.Sign);
		// own pixel icons of the handbook
		if (k.StartsWith("g_") && ModContent.HasAsset("FargoGuide/Assets/Icon/" + k))
			return (Tex("Icon/" + k), null, 0);
		var c = GuideData.Chapters.Find(q => q.k == k);
		if (c?.item != null)
			return It(GuideData.Item(c.item));
		return c?.b.FirstOrDefault(b => !b.Mini) is { } boss && Head(boss.Type) is { } h ? (h, null, 0) : It(ItemID.Book);
	}

	/// <summary>The whole body as the bestiary shows it: a worm is drawn there with its tail. Null when the ordinary sprite is enough.</summary>
	private static Texture2D Body(int npc)
	{
		if (bodies.TryGetValue(npc, out var t))
			return t;
		if (NPCID.Sets.NPCBestiaryDrawOffset.TryGetValue(npc, out var o) && o.CustomTexturePath is { Length: > 0 } path && ModContent.RequestIfExists<Texture2D>(path, out var a, AssetRequestMode.ImmediateLoad))
			t = a.Value;
		// some mods give the sheet with all frames here, the ordinary way knows how to cut it
		if (t != null && npc >= NPCID.Count && Main.npcFrameCount[npc] is > 1 and var n && t.Height % n == 0)
		{
			if (t.Height >= Measure.Ready(TextureAssets.Npc[npc]).Height * .8f)
				t = null;
		}
		return bodies[npc] = t;
	}
	private static readonly Dictionary<int, Texture2D> bodies = new();
	private static readonly Dictionary<int, (NPC n, uint frame)> alive = new();

	/// <summary>Frame of the walking or flying creature right now: the same animation as in the bestiary.</summary>
	private static Rectangle Moving(int npc, Texture2D t)
	{
		var still = Measure.Beast(npc, t, false, () => MobFrame(npc, t)).frame;
		if (!alive.TryGetValue(npc, out var q))
		{
			var n = new NPC();
			n.SetDefaults(npc);
			n.IsABestiaryIconDummy = true;
			if (NPCID.Sets.NPCBestiaryDrawOffset.TryGetValue(npc, out var o))
				n.velocity.X = o.Velocity;
			q = (n, 0);
		}
		if (q.n != null && q.frame != Main.GameUpdateCount)
		{
			try { q.n.FindFrame(); }
			catch { q.n = null; }
			q.frame = (uint)Main.GameUpdateCount;
		}
		alive[npc] = q;
		return !stiff.Contains(npc) && q.n != null && q.n.frame.Size() == still.Size() && t.Bounds.Contains(q.n.frame) ? q.n.frame : still;
	}

	/// <summary>Size of a creature in the game, in its own pixels.</summary>
	public static Vector2 Stature(int npc)
	{
		if (Long(npc) is { } l)
			return new Vector2(l.step * l.parts.Length * .9f, l.step * l.parts.Length * .9f / LongAspect);
		return Flesh(npc).Size() * (Body(npc) != null ? 1 : ContentSamples.NpcsByNetId[npc].scale);
	}

	/// <summary>Pinky, the small and the coloured slimes have numbers below zero: they share the sheet of their kind.</summary>
	internal static int Kin(int npc) => npc < 0 ? NPCID.FromNetId(npc) : npc;

	/// <summary>Sheet the creature is drawn from.</summary>
	internal static Texture2D Skin(int npc, out bool whole)
	{
		var b = Body(npc);
		whole = b != null;
		return b ?? Measure.Ready(TextureAssets.Npc[Kin(npc)]);
	}

	/// <summary>Visible part of the creature inside its frame.</summary>
	internal static Rectangle Flesh(int npc)
	{
		var t = Skin(npc, out bool whole);
		return Measure.Beast(npc, t, whole, () => MobFrame(npc, t)).flesh;
	}

	/// <summary>For checks: called with the size at which every creature is seen on the page.</summary>
	internal static Action<int, float, float> Watch;

	/// <summary>Creature with its real sprite.</summary>
	public static void Mob(int npc, float x, float y, float w, float h, string note = null, float max = 3f, bool flip = false, bool link = true, bool exact = false)
	{
		if (link && In(x, y, w, h))
		{
			string about = Lang.GetNPCNameValue(npc) + (note != null ? "\n" + note : "");
			if (Progress.ChapterOf(npc) is { } boss)
				LeadTo(GuideData.Chapters.FindIndex(c => c.k == boss), GuideData.Chapters.Find(c => c.k == boss).Name + (note != null ? "\n" + note : ""));
			else if (Card == -npc || !Wild.Has(npc))
				HoverText = about;
			else
				Lead(-npc, about);
		}
		if (!exact && Progress.ChapterOf(npc) is { } ch)
		{
			// bosses are made of many parts, so their map icon stands for them
			Symbol(ch, x + w / 2, y + h / 2, Math.Min(w, h) * .92f);
			return;
		}
		if (!exact && GuideData.Chapters.Any(c => c.b.Any(b => b.Mini && b.Type == npc)) && Head(npc) is { } face)
		{
			Pixels(face, null, x + w / 2, y + h / 2, w * .92f, h * .92f, 2.4f);
			return;
		}
		if (Long(npc) != null)
		{
			Watch?.Invoke(npc, w, h);
			Serpent(npc, x, y, w, h, flip);
			return;
		}
		var t = Skin(npc, out bool whole);
		var src = whole ? t.Bounds : Moving(npc, t);
		// only what is visible counts: a small creature fills its place as well as a large one
		var f = Flesh(npc);
		float px = K * Main.UIScale, sc = Math.Min(Math.Min(w / f.Width, h / f.Height), Math.Max(max, 34f / Math.Max(f.Width, f.Height))) * px;
		sc = (sc >= 1 && !exact ? MathF.Floor(sc * 4) / 4 : sc) / px;
		Watch?.Invoke(npc, f.Width * sc, f.Height * sc);
		var from = new Vector2(f.X + f.Width / 2f, f.Y + f.Height / 2f);
		if (flip)
			from.X = src.Width - from.X;
		var at = P(x + w / 2, y + h / 2);
		float a = Alpha;
		var tint = MobColor(npc);
		var fx = flip ? SpriteEffects.FlipHorizontally : 0;
		sharp.Add(() =>
		{
			Sb.Draw(t, at + new Vector2(1.6f, 2.4f) * K, src, Color.Black * .20f * a, 0, from, sc * K, fx, 0);
			Sb.Draw(t, at, src, Color.White * a, 0, from, sc * K, fx, 0);
			// slimes are grey and get their colour from a second layer, exactly as in the game
			if (tint != default)
				Sb.Draw(t, at, src, tint * a, 0, from, sc * K, fx, 0);
		});
	}

	/// <summary>Creatures made of many parts: the parts from head to tail in the order of the game and the step between them.</summary>
	public static (int[] parts, float step)? Long(int npc) => npc switch
	{
		NPCID.WyvernHead => (new[] { 87, 88, 89, 89, 89, 89, 89, 88, 89, 89, 90, 91, 92 }, 40),
		NPCID.CultistDragonHead => (new[] { 454, 455, 456, 455, 455, 455, 456, 455, 455, 455, 456, 455, 457, 458, 459 }, 34),
		NPCID.DevourerHead => (new[] { 7, 8, 8, 8, 8, 8, 8, 8, 9 }, 27),
		NPCID.SolarCrawltipedeHead => (new[] { 412, 413, 413, 413, 413, 413, 413, 413, 413, 413, 414 }, 31),
		// the bestiary shows only the front half of these
		NPCID.BoneSerpentHead => Worm(39, 40, 41, 11),
		NPCID.GiantWormHead => Worm(10, 11, 12, 9),
		NPCID.DiggerHead => Worm(95, 96, 97, 10),
		NPCID.SeekerHead => Worm(98, 99, 100, 11),
		NPCID.LeechHead => Worm(117, 118, 119, 9),
		NPCID.DuneSplicerHead => Worm(510, 511, 512, 10),
		NPCID.TombCrawlerHead => Worm(513, 514, 515, 9),
		NPCID.BloodEelHead => Worm(621, 622, 623, 10),
		NPCID.StardustWormHead => Worm(402, 403, 404, 10),
		_ => null
	};

	/// <summary>Head, as many middle parts as needed, tail. The parts follow each other at the distance the game keeps.</summary>
	private static (int[], float) Worm(int head, int body, int tail, int n) => (Enumerable.Repeat(body, n - 2).Prepend(head).Append(tail).ToArray(), Math.Max(10, ContentSamples.NpcsByNetId[body].width * ContentSamples.NpcsByNetId[body].scale));

	/// <summary>Width and height a long creature needs, as a proportion.</summary>
	public const float LongAspect = 2.3f;

	/// <summary>The whole body on a wave, every part turned along it. The sheets look upwards: who has a back and a belly is mirrored on the way to the left, exactly as in the game, or it would lie on its back.</summary>
	private static void Serpent(int npc, float x, float y, float w, float h, bool flip)
	{
		var (parts, step) = Long(npc).Value;
		bool mirrored = npc is NPCID.WyvernHead or NPCID.CultistDragonHead or NPCID.BloodEelHead;
		foreach (int p in parts)
			Measure.Ready(TextureAssets.Npc[p]);
		float length = step * (parts.Length - 1);
		// the wave is walked in small steps, so that the parts keep their distance
		Vector2 At(float t) => new(t * length * .86f, MathF.Sin(t * MathHelper.TwoPi + .4f) * length * .13f);
		var points = new Vector2[parts.Length];
		float walked = 0;
		int n = 0;
		var last = At(0);
		for (int i = 0; i <= 600 && n < points.Length; i++)
		{
			var q = At(i / 560f);
			walked += Vector2.Distance(q, last);
			last = q;
			if (walked >= n * step)
				points[n++] = q;
		}
		while (n < points.Length)
			points[n++] = last;
		var middle = new Vector2((points.Min(p => p.X) + points.Max(p => p.X)) / 2, (points.Min(p => p.Y) + points.Max(p => p.Y)) / 2);
		float thick = TextureAssets.Npc[parts[1]].Value.Width, s = Math.Min(w / (points.Max(p => p.X) - points.Min(p => p.X) + thick), h / (points.Max(p => p.Y) - points.Min(p => p.Y) + thick)), a = Alpha;
		var at = P(x + w / 2, y + h / 2);
		sharp.Add(() =>
		{
			foreach (bool shade in new[] { true, false })
				for (int i = parts.Length - 1; i >= 0; i--)
				{
					var t = TextureAssets.Npc[parts[i]].Value;
					var src = new Rectangle(0, 0, t.Width, t.Height / Math.Max(1, Main.npcFrameCount[parts[i]]));
					var d = points[Math.Max(0, i - 1)] - points[Math.Min(points.Length - 1, i + 1)];
					var p = points[i] - middle;
					if (flip)
						(d.X, p.X) = (-d.X, -p.X);
					Sb.Draw(t, at + p * s * K + (shade ? new Vector2(1.6f, 2.6f) * K : Vector2.Zero), src, (shade ? Color.Black * .2f : Color.White) * a, MathF.Atan2(d.Y, d.X) + MathHelper.PiOver2, src.Size() / 2, s * K, mirrored && !flip ? SpriteEffects.FlipHorizontally : 0, 0);
				}
		});
	}

	private static Color MobColor(int npc)
	{
		// these get their colours from the game while they move
		float hue = Main.GlobalTimeWrappedHourly;
		if (npc == NPCID.RainbowSlime)
			return Main.DiscoColor;
		if (npc == NPCID.EmpressButterfly)
			return Main.hslToRgb(hue * .16f % 1, 1, .74f);
		if (npc == NPCID.ShimmerSlime)
			return Color.Lerp(new Color(255, 176, 250), new Color(170, 205, 255), .5f + .5f * MathF.Sin(hue * 1.6f));
		if (!ContentSamples.NpcsByNetId.TryGetValue(npc, out var s) || s.color == default)
			return default;
		return s.color;
	}
}
