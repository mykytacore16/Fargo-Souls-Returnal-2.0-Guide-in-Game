using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>
/// Short animations: how a weapon hits, what a thing does, how a creature attacks. Items go by their type, creatures by their type with a minus.
/// A picture is read only when its page is shown, and only the last few stay in memory.
/// </summary>
internal static class Demos
{
	internal class Film
	{
		public string File;
		public int Columns, Frames, W, H, Ticks;
		public Texture2D Tex;
		public long Used;
		public bool Broken;
		/// <summary>The frame that has to be on the screen now.</summary>
		public Rectangle Now
		{
			get
			{
				int i = (int)(Main.GlobalTimeWrappedHourly * 60 / Ticks) % Frames;
				return new Rectangle(i % Columns * W, i / Columns * H, W, H);
			}
		}
	}

	private const int Keep = 12;
	private static Dictionary<int, Film> all = new();
	private static Mod mod;

	/// <summary>Call it when the items of all mods are known.</summary>
	public static void Load(Mod m)
	{
		Unload();
		mod = m;
		if (Main.dedServ || m.GetFileBytes("Assets/gif.json") is not { } list)
			return;
		var films = new Dictionary<string, Film>();
		var same = new List<(string id, string of)>();
		foreach (var (id, v) in JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(list))
		{
			if (v.ValueKind == JsonValueKind.String)
			{
				same.Add((id, v.GetString()));
				continue;
			}
			int[] n = v.EnumerateArray().Select(q => q.GetInt32()).ToArray();
			films[id] = new Film { File = "Assets/Gif/" + id.Replace(':', '_').Replace('/', '_') + ".sheet", Columns = n[0], Frames = n[1], W = n[2], H = n[3], Ticks = n[4] };
		}
		// pieces of one armor and parts of one boss share a picture
		foreach (var (id, of) in same)
			if (films.TryGetValue(of, out var f))
				films[id] = f;
		foreach (var (id, f) in films)
			if (Type(id) is var type && type != 0)
				all[type] = f;
	}

	/// <summary>Terraria/757, Mod/Item, n:551 or n:Mod/Creature.</summary>
	private static int Type(string id) => !id.StartsWith("n:") ? GuideData.Item(id) : int.TryParse(id.AsSpan(2), out int n) ? -n : ModContent.TryFind(id[2..], out ModNPC m) ? -m.Type : 0;

	public static void Unload()
	{
		var old = all.Values.Distinct().Where(f => f.Tex != null).Select(f => f.Tex).ToList();
		all = new();
		mod = null;
		if (old.Count > 0)
			Main.QueueMainThreadAction(() => old.ForEach(t => t.Dispose()));
	}

	public static bool Has(int type) => Get(type) != null;

	internal static Film Get(int type) => all.TryGetValue(type, out var f) && !f.Broken ? f : null;

	/// <summary>Only from the drawing code: textures are made on the main thread.</summary>
	internal static Texture2D Picture(Film f)
	{
		f.Used = Environment.TickCount64;
		if (f.Tex != null || f.Broken)
			return f.Tex;
		try
		{
			using var s = new MemoryStream(Studio.Read(mod, f.File));
			f.Tex = Texture2D.FromStream(Main.graphics.GraphicsDevice, s);
		}
		catch (Exception e)
		{
			f.Broken = true;
			mod.Logger.Warn("The animation cannot be read: " + f.File, e);
			return null;
		}
		// what was on the screen a moment ago may still wait in the queue of the pen
		var old = all.Values.Distinct().Where(q => q.Tex != null).OrderByDescending(q => q.Used).Skip(Keep).Where(q => f.Used - q.Used > 2000).ToList();
		foreach (var q in old)
		{
			q.Tex.Dispose();
			q.Tex = null;
		}
		return f.Tex;
	}
}

/// <summary>The thing or the creature (type with a minus) at work: a moving photo glued into the journal. The block is as large as the photo, never larger than asked for.</summary>
internal class Demo : Block
{
	private const float Side = 8, Head = 16, Foot = 12;
	private readonly int type, seed;
	private readonly float w, h;

	public Demo(int type, float maxW, float maxH, int seed)
	{
		this.type = type;
		this.seed = Math.Abs(seed % 1000);
		if (Demos.Get(type) is not { } f)
		{
			W = H = 0;
			return;
		}
		// a small picture is not blown up into large squares
		float s = Math.Min(Math.Min((maxW - Side * 2) / f.W, (maxH - Head - Foot) / f.H), 2.2f);
		w = f.W * s;
		h = f.H * s;
		W = w + Side * 2;
		H = h + Head + Foot;
	}

	public override void Draw(float x, float y)
	{
		if (Demos.Get(type) is not { } f || Demos.Picture(f) is not { } t)
			return;
		// the size on the screen goes in quarters of a pixel, so the paper is cut to what is really drawn
		float px = Book.K * Main.UIScale, s = w / f.W * px;
		s = (s >= 1 ? MathF.Floor(s * 4 + .02f) / 4 : s) / px;
		float pw = f.W * s, ph = f.H * s, cx = x + W / 2, cy = y + Head + h / 2, l = cx - pw / 2, u = cy - ph / 2;
		var (th, pivot) = (Book.Th, Book.Pivot);
		// the photo stands straight, or its dots would break; the paper under it does not
		Book.Pivot = new Vector2(cx, cy);
		Book.Th = Lean(seed, .016f);
		var dot = Book.Tex("Pixel");
		Book.Img(dot, l - Side + 3, u - Side + 4, pw + Side * 2, ph + Side + Foot, new Color(70, 40, 30) * .20f);
		Book.Img(dot, l - Side, u - Side, pw + Side * 2, ph + Side + Foot, new Color(253, 247, 234));
		Book.Frame(l - Side + 1, u - Side + 1, pw + Side * 2 - 2, ph + Side + Foot - 2, Book.Ink * .55f, 1.1f, seed);
		Book.Th = 0;
		Book.Pixels(t, f.Now, cx, cy, w, h, shade: false);
		(Book.Th, Book.Pivot) = (th, pivot);
		Book.Over(() =>
		{
			Book.Frame(l - 1, u - 1, pw + 2, ph + 2, Book.Ink, 1.5f, seed + 1);
			Tape(l + 7, u - 4, -.62f + Lean(seed + 2, .12f));
			Tape(l + pw - 7, u - 4, .62f + Lean(seed + 5, .12f));
		});
	}

	/// <summary>Bit of tape over a corner.</summary>
	private static void Tape(float x, float y, float angle)
	{
		var (th, pivot) = (Book.Th, Book.Pivot);
		(Book.Th, Book.Pivot) = (angle, new Vector2(x, y));
		Book.Img(Book.Tex("Tape"), x - 19, y - 7.5f, 38, 15, Color.Lerp(Color.White, Book.Paint, .5f));
		(Book.Th, Book.Pivot) = (th, pivot);
	}
}
