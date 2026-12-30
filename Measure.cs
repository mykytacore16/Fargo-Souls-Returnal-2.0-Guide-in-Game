using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>
/// Where in its frame a sprite really is. Half of the frame of an antlion is air, and an antlion must not look tiny because of that.
/// The sprites of the game and of Fargo's mods were measured in advance, those of other mods are measured when they are met.
/// </summary>
internal static class Measure
{
	/// <summary>Item: size of the frame and the visible part of it.</summary>
	private static readonly Dictionary<string, (int w, int h, Rectangle r)> items = new();
	/// <summary>Creature: its frame on the sheet and the part of the frame that is visible in at least one step of the animation.</summary>
	private static readonly Dictionary<string, (int w, int h, Rectangle frame, Rectangle flesh)> beasts = new();
	private static readonly Dictionary<int, Rectangle> item = new();
	private static readonly Dictionary<int, (Rectangle frame, Rectangle flesh)> beast = new();

	private static string Key(int type) => type < ItemID.Count ? type.ToString() : ItemLoader.GetItem(type)?.FullName ?? "";
	private static string NpcKey(int npc) => npc < NPCID.Count ? npc.ToString() : NPCLoader.GetNPC(npc)?.FullName ?? "";

	public static void Load(Mod mod)
	{
		item.Clear();
		beast.Clear();
		if (!mod.FileExists("Assets/measure.bin"))
			return;
		using var r = new BinaryReader(new MemoryStream(mod.GetFileBytes("Assets/measure.bin")));
		Rectangle Box() => new(r.ReadInt16(), r.ReadInt16(), r.ReadInt16(), r.ReadInt16());
		for (int n = r.ReadInt32(); n > 0; n--)
			items[r.ReadString()] = (r.ReadInt16(), r.ReadInt16(), Box());
		for (int n = r.ReadInt32(); n > 0; n--)
			beasts[r.ReadString()] = (r.ReadInt16(), r.ReadInt16(), Box(), Box());
	}

	private static Rectangle Seen(Color[] px, int w, int h)
	{
		int x0 = w, y0 = h, x1 = -1, y1 = -1;
		for (int i = 0; i < px.Length; i++)
			if (px[i].A > 40)
			{
				int x = i % w, y = i / w;
				x0 = Math.Min(x0, x); x1 = Math.Max(x1, x);
				y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
			}
		return x1 < x0 ? new Rectangle(0, 0, w, h) : new Rectangle(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
	}

	/// <summary>The same, asked while a page is laid out: known things are not read from the disk for that.</summary>
	public static Rectangle Shape(int type)
	{
		if (item.TryGetValue(type, out var r))
			return r;
		if (Main.itemAnimations[type] == null && items.TryGetValue(Key(type), out var k))
			return k.r;
		var t = Ready(TextureAssets.Item[type]);
		return Item(type, t, Main.itemAnimations[type]?.GetFrame(t) ?? t.Frame());
	}

	/// <summary>Visible part of the picture of an item.</summary>
	public static Rectangle Item(int type, Texture2D t, Rectangle src)
	{
		if (item.TryGetValue(type, out var r))
			return r;
		// a thing that turns around is as large as all its steps together, or it would jump out of its place
		int steps = Main.itemAnimations[type] is Terraria.DataStructures.DrawAnimationVertical { NotActuallyAnimating: false, TicksPerFrame: < 1000, FrameCount: > 1 } v ? v.FrameCount : 1, high = t.Height / steps;
		if (steps == 1 && items.TryGetValue(Key(type), out var k) && k.w == src.Width && k.h == src.Height)
			return item[type] = k.r;
		try
		{
			var px = new Color[src.Width * src.Height];
			var (cols, rows) = (new int[src.Width], new int[src.Height]);
			for (int i = 0; i < steps; i++)
			{
				t.GetData(0, steps == 1 ? src : new Rectangle(src.X, i * high, src.Width, src.Height), px, 0, px.Length);
				for (int n = 0; steps > 1 && n < px.Length; n++)
					if (px[n].A > 40)
					{
						cols[n % src.Width]++;
						rows[n / src.Width]++;
					}
			}
			if (steps > 1)
			{
				// sparks that fly around it may reach a little over the edge, or the thing itself would become tiny
				static (int from, int to) Core(int[] l)
				{
					int a = Array.FindIndex(l, n => n > 0), b = Array.FindLastIndex(l, n => n > 0), over = (b - a + 1) / 10;
					bool Dense(int n) => n > l.Max() * .14f;
					return a < 0 ? (0, l.Length - 1) : (Math.Min(Array.FindIndex(l, Dense), a + over), Math.Max(Array.FindLastIndex(l, Dense), b - over));
				}
				var (w, h) = (Core(cols), Core(rows));
				r = new Rectangle(w.from, h.from, w.to - w.from + 1, h.to - h.from + 1);
			}
			else
				r = Seen(px, src.Width, src.Height);
		}
		catch { r = new Rectangle(0, 0, src.Width, src.Height); }
		return item[type] = r;
	}

	/// <summary>Frame of a creature on its sheet and its visible part, counted from the corner of the frame.</summary>
	public static (Rectangle frame, Rectangle flesh) Beast(int npc, Texture2D t, bool whole, Func<Rectangle> find)
	{
		if (beast.TryGetValue(npc, out var b))
			return b;
		if (beasts.TryGetValue(NpcKey(npc), out var k) && k.w == t.Width && k.h == t.Height)
			return beast[npc] = (k.frame, k.flesh);
		var f = whole ? t.Bounds : find();
		var flesh = new Rectangle(0, 0, f.Width, f.Height);
		try
		{
			// wings go up and down: the largest extent of all steps counts, and nothing jumps when the creature moves
			Rectangle? all = null;
			for (int y = f.Y, n = 0; y + f.Height <= t.Height && n < 30; y += f.Height, n++)
			{
				var px = new Color[f.Width * f.Height];
				t.GetData(0, new Rectangle(f.X, y, f.Width, f.Height), px, 0, px.Length);
				if (px.Count(c => c.A > 40) < 14)
					continue;
				var one = Seen(px, f.Width, f.Height);
				all = all is { } a ? Rectangle.Union(a, one) : one;
				if (whole)
					break;
			}
			flesh = all ?? flesh;
		}
		catch { }
		return beast[npc] = (f, flesh);
	}

	/// <summary>Writes down everything that was measured (used once, when the mod is made).</summary>
	internal static byte[] Save()
	{
		var s = new MemoryStream();
		var w = new BinaryWriter(s);
		void Box(Rectangle r) { w.Write((short)r.X); w.Write((short)r.Y); w.Write((short)r.Width); w.Write((short)r.Height); }
		var its = item.Where(q => TextureAssets.Item[q.Key].IsLoaded).ToList();
		w.Write(its.Count);
		foreach (var (type, r) in its)
		{
			var t = TextureAssets.Item[type].Value;
			var src = Main.itemAnimations[type]?.GetFrame(t) ?? t.Bounds;
			w.Write(Key(type)); w.Write((short)src.Width); w.Write((short)src.Height); Box(r);
		}
		w.Write(beast.Count);
		foreach (var (npc, q) in beast)
		{
			var t = Book.Skin(npc, out _);
			w.Write(NpcKey(npc)); w.Write((short)t.Width); w.Write((short)t.Height); Box(q.frame); Box(q.flesh);
		}
		return s.ToArray();
	}

	/// <summary>Reads the picture of an item or of a creature (with a minus) in the background, before the page is opened.</summary>
	public static void Fetch(int id)
	{
		var a = id > 0 && id < TextureAssets.Item.Length ? TextureAssets.Item[id] : id < 0 && -id < TextureAssets.Npc.Length ? TextureAssets.Npc[-id] : null;
		if (a is { State: AssetState.NotLoaded } && !Studio.Now)
			Main.Assets.Request<Texture2D>(a.Name, AssetRequestMode.AsyncLoad);
	}

	/// <summary>The picture itself. When it is still on its way, the game waits for it.</summary>
	public static Texture2D Ready(Asset<Texture2D> a)
	{
		if (a.State == AssetState.NotLoaded)
			Main.Assets.Request<Texture2D>(a.Name, AssetRequestMode.ImmediateLoad);
		else if (a.State == AssetState.Loading)
			a.Wait();
		return a.Value;
	}
}
