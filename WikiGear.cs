using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FargoGuide;

// Everything about gear that the game itself can count: sets of armor, projectiles, hooks, wings, mounts, modifiers and comparisons.

/// <summary>Words and numbers of the gear pages.</summary>
internal static class Told
{
	public static string Num(float f, string format = "0.#") => f.ToString(format, CultureInfo.InvariantCulture).Replace(".", FargoGuide.Russian ? "," : ".");
	/// <summary>A number with a word in the right form. The forms are written one after another: one, two, five.</summary>
	public static string Many(string key, float v)
	{
		var f = FargoGuide.T(key).Split('|');
		float r = MathF.Round(v, 1);
		int n = Math.Abs((int)r);
		bool whole = r == (int)r;
		return Num(v) + " " + (!whole ? f[1] : FargoGuide.Russian ? f[n % 10 == 1 && n % 100 != 11 ? 0 : n % 10 is > 1 and < 5 && n % 100 is < 11 or > 14 ? 1 : 2] : f[n == 1 ? 0 : 1]);
	}
	/// <summary>Dots in a tick to blocks in a second.</summary>
	public static float Blocks(float speed) => speed * 60 / 16;
	/// <summary>Lines of the game as sentences. A line that goes on with a small letter belongs to the one before it.</summary>
	public static string Sentences(IEnumerable<string> l)
	{
		var all = l.Select(q => q.Trim()).Where(q => q.Length > 0).ToList();
		return string.Join(" ", all.Select((q, n) => q[^1] is '.' or '!' or '?' or '»' or ':' or ',' || n + 1 < all.Count && char.IsLower(all[n + 1][0]) ? q : q + "."));
	}
	public static string About(int type) => Sentences(Info.Tooltip(type));
	/// <summary>A price as in the game: numbers with coins beside them, the two largest kinds. The right end is given, the width comes back.</summary>
	public static float Purse(int v, float right, float y, float scale, Color c)
	{
		const float Coin = 15;
		float x = right;
		foreach (var (n, coin) in Enumerable.Reverse(Coins(v)))
		{
			x -= Coin;
			Main.instance.LoadItem(coin);
			var t = TextureAssets.Item[coin].Value;
			Book.Pixels(t, Main.itemAnimations[coin]?.GetFrame(t) ?? t.Bounds, x + Coin / 2, y + 11 * scale, Coin, Coin + 2, 1.2f);
			string s = n.ToString();
			x -= Book.Width(s, scale) + 3;
			Book.Text(s, x, y, scale, c);
			x -= 6;
		}
		return right - x - 6;
	}
	public static float PurseWidth(int v, float scale) => Coins(v).Sum(q => Book.Width(q.n.ToString(), scale) + 24) - 6;
	private static List<(int n, int coin)> Coins(int v) => new[] { (v / 1000000, (int)ItemID.PlatinumCoin), (v / 10000 % 100, ItemID.GoldCoin), (v / 100 % 100, ItemID.SilverCoin), (v % 100, ItemID.CopperCoin) }.Where(q => q.Item1 > 0).Take(2).ToList();
	/// <summary>A name in lines, with "and three more" kept in one piece.</summary>
	public static List<string> Name(int[] t, float w, float scale)
	{
		var l = Book.Wrap(Lang.GetItemNameValue(t[0]), w, scale);
		if (t.Length < 2)
			return l;
		string more = FargoGuide.T("GearMore", t.Length - 1);
		if (Book.Width(l[^1] + " " + more, scale) <= w)
			l[^1] += " " + more;
		else
			l.Add(more);
		return l;
	}
	/// <summary>The other things of a group by name, for the hint under the mouse.</summary>
	public static string Equal(int[] t) => t.Length < 2 ? null : FargoGuide.T("GearEqual", string.Join(", ", t.Skip(1).Take(9).Select(Lang.GetItemNameValue)));
	public static bool Fake(Item i) => i.type <= 0 || ItemID.Sets.Deprecated[i.type] || i.Name.Length == 0;
}

/// <summary>Numbers line by line, joined with dots as in a list written by hand, and a small remark under them.</summary>
internal class Lines : Block
{
	protected readonly List<(string k, string v)> l = new();
	protected List<string> foot = new();
	protected int seed, price;
	protected const float S = .90f, L = 22.5f, FS = .80f, FL = 18.4f;
	public int Count => l.Count;
	protected Lines() { }
	public Lines(IEnumerable<(string, string)> all, string foot, int seed, float w)
	{
		this.seed = seed;
		l.AddRange(all);
		Close(foot, w);
	}
	protected void Close(string remark, float w)
	{
		W = w;
		foot = Fit(remark, w, FS);
		H = l.Count * L + 2 + (foot.Count > 0 ? foot.Count * FL + 5 : 0);
	}
	public override void Draw(float x, float y)
	{
		foreach (var (k, v) in l)
		{
			// a long word gets smaller letters, it never runs into the other one
			float want = v == null ? Told.PurseWidth(price, S) : Book.Width(v, S), kw = Book.Width(k, S), ks = Math.Min(S, S * (W - Math.Min(want, W * .45f) - 12) / Math.Max(1, kw));
			kw = Book.Width(k, ks);
			float vs = v == null ? S : Math.Min(S, S * (W - kw - 12) / Math.Max(1, want)), vw = v == null ? want : Book.Width(v, vs);
			Book.Text(k, x, y + (S - ks) * 13, ks, Book.Ink);
			for (float q = x + kw + 6; q < x + W - vw - 6; q += 7)
				Book.Img(Book.Tex("Pixel"), q, y + 15.5f + MathF.Sin(q * .21f + seed) * .6f, 2.2f, 1.6f, Book.Faded * .55f);
			if (v == null)
				Told.Purse(price, x + W, y, S, Book.Accent);
			else
				Book.Text(v, x + W - vw, y + (S - vs) * 13, vs, Book.Accent);
			y += L;
		}
		Text(foot, x, y + 5, FS, FL, Book.Faded);
	}
}

/// <summary>Rarity, stack, research and number of a thing in one modest line. The dot has the colour of the name in the game.</summary>
internal class Passport : Block
{
	private readonly List<string> text;
	private readonly int rare;
	private const float S = .80f, L = 18.4f;
	public Passport(int type, float w)
	{
		var i = ContentSamples.ItemsByType[type];
		rare = i.rare;
		var l = new List<string>();
		if (rare is >= -1 and <= 11 or -11 or -12 or -13)
			l.Add(FargoGuide.T("GearRare", FargoGuide.T("GearRare" + (rare < 0 ? "M" + -rare : rare))));
		if (i.maxStack > 1)
			l.Add(FargoGuide.T("GearStack", i.maxStack));
		// only Journey Mode asks for research
		if (i.ResearchUnlockCount > 0 && Main.GameModeInfo.IsJourneyMode)
			l.Add(FargoGuide.T("GearStudy", i.ResearchUnlockCount));
		if (i.ModItem is { } m)
			l.Add(FargoGuide.T("GearMod", Info.Clean(m.Mod.DisplayName)));
		text = Fit(string.Join(", ", l) + ".", w - 17, S);
		if (text.Count > 0 && text[0].Length > 0)
			text[0] = char.ToUpper(text[0][0]) + text[0][1..];
		W = w;
		H = text.Count * L + 2;
	}
	public override void Draw(float x, float y)
	{
		var c = rare == ItemRarityID.Expert ? Main.DiscoColor : rare == ItemRarityID.Master ? new Color(255, (int)(Main.masterColor * 200), 0) : rare == ItemRarityID.Quest ? Colors.RarityAmber : rare >= ItemRarityID.Count ? RarityLoader.GetRarity(rare)?.RarityColor ?? Color.White : Terraria.GameContent.UI.ItemRarity.GetColor(rare);
		Book.Img(Book.Tex("Pixel"), x + 1, y + 4, 10, 10, c);
		Book.Frame(x + 1, y + 4, 10, 10, Book.Ink * .8f, 1.1f, rare & 7);
		Text(text, x + 17, y, S, L, Book.Faded);
	}
}

// ---------------------------------------------------------------- armor

/// <summary>Which pieces of armor belong together. The game knows it only as conditions in its code, so its own sets are written here by the numbers of their pictures, sets of mods are asked.</summary>
internal static class Suits
{
	/// <summary>Heads, bodies, legs that work together, as the game checks them itself. 0: any.</summary>
	private static readonly string[] vanilla =
	{
		"103-105/67/56", "52/32/31", "53/33/32", "54/34/33", "55/35/34", "71/47/43", "166/173/108", "167/174/109", "278/246/234", "1/1/1", "2,72/2/2", "47/28/27", "3/3/3", "4,73/4/4", "48/29/28", "49/30/29", "50/31/30",
		"112/75/64", "180/182/122", "22/14/14", "188/189/129", "7,75/7/7", "157/105,106/98", "14,159/58-63,167,213/0", "5,74/5,48/5,44", "57/37/35", "101,156/66/55", "6/6/6", "46/27/26", "8,76/8,49/8,45", "9/9/9", "58,77/38,50/36,46",
		"11,216/20/19", "78-80/51/47", "161/169/104", "70/46/42", "99/65/54", "29-31/17/16", "32-34/18/17", "35-37/19/18", "83-85/54/49", "86-88/55/50", "89-91/56/51", "41-43,254-258/24,229/23,212", "261/230/213", "82/53/48", "134/95/79",
		"160/168/103", "162/170/105", "171/177/112", "169/175/110", "170/176/111", "189/190/130", "200/198/142", "204/201/145", "203/200/144", "205/202/146,147", "206/203/148", "210/204/152", "211/205/153", "212/206/154,155", "213/207/156", "185/187/127",
	};
	private static Dictionary<int, List<int[]>> by;
	private static readonly HashSet<Mod> asked = new();

	private static void Add(int h, int b, int l)
	{
		var set = new[] { h, b, l };
		foreach (int t in set)
			if (t > 0)
				(by.TryGetValue(t, out var all) ? all : by[t] = new()).Add(set);
	}

	private static void Build()
	{
		if (by != null)
			return;
		by = new();
		var slots = new[] { new Dictionary<int, int>(), new(), new() };
		foreach (var i in ContentSamples.ItemsByType.Values)
			if (i.type < ItemID.Count && !i.accessory && !ItemID.Sets.Deprecated[i.type])
			{
				if (i.headSlot > 0) slots[0].TryAdd(i.headSlot, i.type);
				if (i.bodySlot > 0) slots[1].TryAdd(i.bodySlot, i.type);
				if (i.legSlot > 0) slots[2].TryAdd(i.legSlot, i.type);
			}
		foreach (string s in vanilla)
		{
			var p = s.Split('/').Select((q, n) => q == "0" ? new List<int> { 0 } : q.Split(',').SelectMany(r => { var e = r.Split('-').Select(int.Parse).ToArray(); return Enumerable.Range(e[0], e[^1] - e[0] + 1); }).Select(v => slots[n].GetValueOrDefault(v)).Where(v => v > 0).ToList()).ToList();
			foreach (int h in p[0])
				foreach (int b in p[1])
					foreach (int l in p[2])
						Add(h, b, l);
		}
	}

	/// <summary>A piece of a mod knows its partners itself: all pieces of the same mod are shown to it once.</summary>
	private static void Ask(Mod mod)
	{
		if (!asked.Add(mod))
			return;
		var own = ContentSamples.ItemsByType.Values.Where(i => i.ModItem?.Mod == mod && !i.accessory).ToList();
		List<Item> heads = own.Where(i => i.headSlot > 0).ToList(), bodies = own.Where(i => i.bodySlot > 0).ToList(), legs = own.Where(i => i.legSlot > 0).ToList();
		var air = new Item();
		foreach (var a in own.Where(i => i.headSlot > 0 || i.bodySlot > 0 || i.legSlot > 0))
		{
			if (a.ModItem.GetType().GetMethod("IsArmorSet", new[] { typeof(Item), typeof(Item), typeof(Item) })?.DeclaringType == typeof(ModItem))
				continue;
			var one = new List<Item> { a };
			bool Fits(Item h, Item b, Item l) => a.ModItem.IsArmorSet(h, b, l);
			try
			{
				if (Fits(a.headSlot > 0 ? a : air, a.bodySlot > 0 ? a : air, a.legSlot > 0 ? a : air))
					continue;
				foreach (var h in a.headSlot > 0 ? one : heads)
					foreach (var b in a.bodySlot > 0 ? one : bodies)
						if (Fits(h, b, air))
							Add(h.type, b.type, 0);
						else
							foreach (var l in a.legSlot > 0 ? one : legs)
								if (Fits(h, b, l))
									Add(h.type, b.type, l.type);
			}
			catch { }
		}
	}

	/// <summary>All full sets this piece belongs to, the one that was made together with it first.</summary>
	public static List<int[]> Of(int type)
	{
		Build();
		if (ContentSamples.ItemsByType[type].ModItem is { } m)
			Ask(m.Mod);
		return by.TryGetValue(type, out var l) ? l.OrderBy(s => s.Sum(q => q > 0 ? Math.Abs(q - type) : 0)).ToList() : new();
	}

	private static Player probe;
	private static readonly Dictionary<string, (string text, int plus)> told = new();
	/// <summary>What the whole set gives: the game is asked as if somebody wore it.</summary>
	public static (string text, int plus) Bonus(int[] set)
	{
		string key = string.Join(",", set) + Language.ActiveCulture.Name;
		if (told.TryGetValue(key, out var r))
			return r;
		// nobody else may notice that the set was tried on
		var busy = new bool[Main.maxProjectiles];
		for (int i = 0; i < busy.Length; i++)
			busy[i] = Main.projectile[i].active;
		try
		{
			var p = probe ??= new Player();
			p.whoAmI = Main.maxPlayers;
			for (int i = 0; i < 3; i++)
				p.armor[i] = set[i] > 0 ? ContentSamples.ItemsByType[set[i]].Clone() : new Item();
			(p.head, p.body, p.legs) = (p.armor[0].headSlot, p.armor[1].bodySlot, p.armor[2].legSlot);
			p.statDefense = Player.DefenseStat.Default;
			p.solarCounter = 0;
			p.beetleCounter = 0;
			p.UpdateArmorSets(p.whoAmI);
			r = (Told.Sentences((p.setBonus ?? "").Split('\n').Select(Info.Clean)), Math.Max(0, (int)p.statDefense));
			Array.Clear(p.buffType);
			Array.Clear(p.buffTime);
		}
		catch (Exception e)
		{
			ModContent.GetInstance<FargoGuide>().Logger.Warn("Set " + key + ": " + e.Message);
			r = ("", 0);
		}
		for (int i = 0; i < busy.Length; i++)
			if (Main.projectile[i].active && !busy[i])
				Main.projectile[i].active = false;
		return told[key] = r;
	}

	/// <summary>Clothes that were made together: neighbours in the list of all things whose names begin with the same word.</summary>
	public static int[] Costume(int type)
	{
		var me = ContentSamples.ItemsByType[type];
		static int Slot(Item i) => i.accessory ? -1 : i.headSlot > 0 ? 0 : i.bodySlot > 0 ? 1 : i.legSlot > 0 ? 2 : -1;
		static string Name(Item i) => i.ModItem?.Name ?? ItemID.Search.GetName(i.type);
		var set = new int[3];
		set[Slot(me)] = type;
		string a = Name(me);
		for (int d = 1; d < 4; d++)
			foreach (int t in new[] { type - d, type + d })
			{
				if (!ContentSamples.ItemsByType.TryGetValue(t, out var i) || Slot(i) is not (>= 0 and var s) || set[s] > 0 || i.vanity != me.vanity || i.ModItem?.Mod != me.ModItem?.Mod)
					continue;
				string b = Name(i);
				int n = 0;
				while (n < a.Length && n < b.Length && a[n] == b[n])
					n++;
				// only whole words count
				while (n > 0 && !(n < a.Length && n < b.Length && char.IsUpper(a[n]) && char.IsUpper(b[n])))
					n--;
				if (n > 2)
					set[s] = t;
			}
		return set;
	}
}

/// <summary>The player's character in the whole set, beside it the pieces with what each of them gives.</summary>
internal class Suit : Block
{
	private readonly int[] set;
	private readonly int me, seed;
	private readonly List<(int type, List<string> name, List<string> text, float h)> rows = new();
	private readonly List<string> sum;
	private readonly float dollH, scale, suit;
	private const float Doll = 122, Box = 52, NS = .92f, NL = 21, TS = .80f, TL = 18.4f;
	public override IEnumerable<int> Things => set.Where(t => t > 0);
	public Suit(int[] set, int me, string sum, int seed, float w)
	{
		this.set = set;
		this.me = me;
		this.seed = seed;
		W = w;
		scale = 3;
		dollH = 176;
		float tw = w - Doll - Box - 16;
		foreach (int t in set)
		{
			if (t <= 0)
				continue;
			var i = ContentSamples.ItemsByType[t];
			var name = Fit(Lang.GetItemNameValue(t), tw, NS);
			// the piece this page is about has said everything already
			var text = Fit((i.defense > 0 ? FargoGuide.T("Defense", i.defense) + ". " : "") + (t == me ? "" : Told.About(t)), tw, TS);
			rows.Add((t, name, text, Math.Max(Box + 2, name.Count * NL + text.Count * TL) + 7));
		}
		suit = Book.Suit(set, Box);
		this.sum = Fit(sum, w - Doll - 10, .92f);
		H = Math.Max(dollH + 18, rows.Sum(r => r.h) + (this.sum.Count > 0 ? this.sum.Count * 21 + 6 : 0));
		Tilt = Lean(seed, .008f);
	}
	public override void Draw(float x, float y)
	{
		float feet = y + Math.Max(0, (H - dollH - 18) / 2) + dollH;
		Book.Blot(x - 4, feet - dollH + 2, Doll + 4, dollH + 6, seed, .42f);
		Book.Ring(x + Doll / 2 - 50, feet - dollH + 26, 98, 98, Book.Accent * .55f, 1.6f, seed, 1.05f);
		for (int i = 0; i < 3; i++)
			Book.Line(new[] { new Vector2(x + 14 + i * 5, feet + 1 + i * 4), new Vector2(x + Doll - 14 - i * 9, feet + i * 4) }, Book.Ink * (.65f - i * .13f), 1.8f, seed + i);
		Book.Hero(x + Doll / 2 - 2, feet, scale, set);
		float tx = x + Doll + 8, ty = y;
		foreach (var (t, name, text, h) in rows)
		{
			bool on = t != me && Book.In(tx + Box + 8, ty, W - Doll - Box - 16, name.Count * NL);
			Book.Thing(t, tx, ty, Box, Box, max: 1.7f, same: suit);
			var c = on ? Book.Red : t == me ? Book.Ink : Book.Accent;
			Text(name, tx + Box + 8, ty, NS, NL, c);
			if (t != me)
				Book.Under(tx + Box + 8, ty + name.Count * NL - 2, Book.Width(name[^1], NS), c * (on ? 1 : .55f), on ? 1.8f : 1.1f, seed + t);
			Text(text, tx + Box + 8, ty + name.Count * NL + 1, TS, TL, Book.Ink * .85f);
			if (on)
				Book.Lead(t);
			ty += h;
		}
		Text(sum, tx, ty + 2, .92f, 21, Book.Accent);
	}
}

/// <summary>A thing, its name and a few words about it. Several equal things share one place.</summary>
internal class Kin : Block
{
	private readonly int[] types;
	private readonly string equal;
	private readonly int seed;
	private readonly List<string> name, text, wait;
	private readonly string first;
	private const float Box = 40, NS = .90f, NL = 20.6f, TS = .80f, TL = 18.4f;
	public override IEnumerable<int> Things => types.Take(1);
	/// <param name="gate">Tell which event or boss has to come first.</param>
	public Kin(int[] types, string text, int seed, float w, bool gate = false)
	{
		this.types = types;
		equal = Told.Equal(types);
		this.seed = seed;
		W = w;
		name = Told.Name(types, w - Box - 9, NS);
		this.text = Fit(text, w - Box - 9, TS);
		first = gate ? Gate.Word(types[0]) : null;
		wait = first == null ? new() : Fit(first, w - Box - 9, TS);
		H = Math.Max(Box, name.Count * NL + (this.text.Count + wait.Count) * TL) + 5;
		Tilt = Lean(seed, .014f);
	}
	public override void Draw(float x, float y)
	{
		bool on = Book.In(x + Box + 9, y, W - Box - 9, name.Count * NL);
		if (seed % 3 == 0)
			Book.Blot(x - 4, y - 3, Box + 8, Box + 8, seed, .24f);
		Book.Thing(types[0], x, y, Box, Box, note: equal, first: first);
		Text(name, x + Box + 9, y, NS, NL, on ? Book.Red : Book.Accent);
		Text(wait, x + Box + 9, y + name.Count * NL + 1 + text.Count * TL, TS, TL, Swap.Wait);
		Book.Under(x + Box + 9, y + name.Count * NL - 2, Book.Width(name[^1], NS), (on ? Book.Red : Book.Accent) * (on ? 1 : .55f), on ? 1.8f : 1.1f, seed);
		Text(text, x + Box + 9, y + name.Count * NL + 1, TS, TL, Book.Ink);
		if (on)
			Book.Lead(types[0]);
	}
}

// ---------------------------------------------------------------- projectiles

internal static partial class Book
{
	private static readonly Dictionary<int, (Texture2D t, Rectangle r)> shots = new();
	/// <summary>Picture of a projectile, its first frame. Null when the game draws it out of dust and there is nothing to see.</summary>
	internal static (Texture2D t, Rectangle r)? Shot(int proj)
	{
		if (!shots.TryGetValue(proj, out var s))
		{
			Main.instance.LoadProjectile(proj);
			var t = TextureAssets.Projectile[proj].Value;
			var f = new Rectangle(0, 0, t.Width, t.Height / Math.Max(1, Main.projFrames[proj]));
			var px = new Color[Math.Max(1, f.Width * f.Height)];
			int x0 = f.Width, y0 = f.Height, x1 = 0, y1 = 0, seen = 0;
			if (f.Width * f.Height is > 0 and < 1000000)
			{
				t.GetData(0, f, px, 0, px.Length);
				for (int i = 0; i < px.Length; i++)
					if (px[i].A > 60)
					{
						seen++;
						(x0, x1) = (Math.Min(x0, i % f.Width), Math.Max(x1, i % f.Width));
						(y0, y1) = (Math.Min(y0, i / f.Width), Math.Max(y1, i / f.Width));
					}
			}
			shots[proj] = s = seen < 14 ? (null, default) : (t, new Rectangle(x0, y0, x1 - x0 + 1, y1 - y0 + 1));
		}
		return s.t == null ? null : s;
	}

	/// <summary>Projectile with its real sprite, turned if it has to fly to the right.</summary>
	internal static void Shoot(int proj, float cx, float cy, float w, float h, bool turned, float max = 3)
	{
		if (Shot(proj) is not { } s)
			return;
		float px = K * Main.UIScale, sc = Math.Min(Math.Min(w / (turned ? s.r.Height : s.r.Width), h / (turned ? s.r.Width : s.r.Height)), max) * px;
		sc = (sc >= 1 ? MathF.Floor(sc * 4 + .02f) / 4 : sc) / px;
		var at = P(cx, cy);
		float a = Alpha, rot = turned ? MathHelper.PiOver2 : 0;
		sharp.Add(() =>
		{
			Sb.Draw(s.t, at + new Vector2(1.4f, 2f) * K, s.r, Color.Black * .22f * a, rot, s.r.Size() / 2, sc * K, 0, 0);
			Sb.Draw(s.t, at, s.r, Color.White * a, rot, s.r.Size() / 2, sc * K, 0, 0);
		});
	}
}

/// <summary>What is certain about the projectile of a thing.</summary>
internal static class Flight
{
	/// <summary>Projectiles of the game that really go through walls: checked in its code, because many others only look for walls in another way.</summary>
	private static readonly HashSet<int> through = new() { ProjectileID.VilethornBase, ProjectileID.VilethornTip, ProjectileID.NettleBurstRight, ProjectileID.NettleBurstLeft, ProjectileID.NettleBurstEnd, ProjectileID.CrystalVileShardHead, ProjectileID.CrystalVileShardShaft, ProjectileID.SporeCloud, ProjectileID.DeathSickle, ProjectileID.DD2SquireSonicBoom, ProjectileID.FinalFractal };
	/// <summary>These go through any number of enemies and do not burst or turn back at the first one.</summary>
	private static readonly HashSet<int> endless = new(through.Where(p => p is not (ProjectileID.DeathSickle or ProjectileID.DD2SquireSonicBoom))) { ProjectileID.JestersArrow, ProjectileID.QuarterNote, ProjectileID.EighthNote, ProjectileID.TiedEighthNote, ProjectileID.ShadowBeamFriendly, ProjectileID.RainbowFront, ProjectileID.Typhoon, ProjectileID.MoonlordBullet };
	/// <summary>Count hits in some other way: they stick, bounce between enemies or grow in one place.</summary>
	private static readonly HashSet<int> odd = new() { ProjectileID.NailFriendly, ProjectileID.ZapinatorLaser, ProjectileID.NebulaArcanum, ProjectileID.SharpTears, ProjectileID.LightsBane, ProjectileID.BladeOfGrass, ProjectileID.BoneJavelin, ProjectileID.Daybreak };
	/// <summary>Things held in the hand, thrown and returning, on a chain or on a string.</summary>
	public static bool Held(Projectile p) => p.ownerHitCheck || p.hide && p.aiStyle != ProjAIStyleID.StickProjectile || p.aiStyle is ProjAIStyleID.Boomerang or ProjAIStyleID.Hook or ProjAIStyleID.Harpoon or ProjAIStyleID.Flail or ProjAIStyleID.Spear or ProjAIStyleID.Drill or ProjAIStyleID.HeldProjectile or ProjAIStyleID.Yoyo or 161 or 165 or ProjAIStyleID.Flairon or 188 or 190 or 191;

	/// <summary>Movements that keep the speed they begin with, at least on the first blocks.</summary>
	private static readonly HashSet<int> steady = new() { ProjAIStyleID.Arrow, ProjAIStyleID.ThrownProjectile, ProjAIStyleID.Bounce, ProjAIStyleID.Stream, ProjAIStyleID.GroundProjectile, ProjAIStyleID.Explosive, ProjAIStyleID.MusicNote, ProjAIStyleID.CrystalShard, ProjAIStyleID.Beam, ProjAIStyleID.ColdBolt, ProjAIStyleID.GemStaffBolt, ProjAIStyleID.SmallFlying, ProjAIStyleID.Leaf, ProjAIStyleID.Inferno, ProjAIStyleID.LostSoul, ProjAIStyleID.Typhoon, ProjAIStyleID.Bubble, ProjAIStyleID.InfluxWaver, ProjAIStyleID.Nail, ProjAIStyleID.ToxicBubble, ProjAIStyleID.StickProjectile };
	public static bool Flies(Projectile p) => steady.Contains(p.aiStyle) && p.type != ProjectileID.ZapinatorLaser && !Held(p) && p.extraUpdates < 20;

	public static Projectile Of(Item i) => i.shoot > 0 && ContentSamples.ProjectilesByType.TryGetValue(i.shoot, out var p) ? p : null;
	public static bool Summoned(Item i, Projectile p) => p != null && i.damage > 0 && (i.sentry || p.sentry || p.minion && p.minionSlots > 0 || i.type == ItemID.StardustDragonStaff);

	/// <summary>How many times one projectile may hit. 0: not known for sure, -1: no limit.</summary>
	public static int Hits(Item i)
	{
		if (Of(i) is not { } p || i.damage <= 0 || i.useAmmo > 0 || i.accessory || !p.friendly || Held(p) || Summoned(i, p) || i.pick + i.axe + i.hammer > 0 || odd.Contains(p.type) || i.ammo == AmmoID.Rocket)
			return 0;
		if (endless.Contains(p.type))
			return -1;
		bool mod = i.ModItem != null || p.ModProjectile != null;
		if (mod && (i.channel || i.noUseGraphic && !i.consumable))
			return 0;
		return p.penetrate > 1 ? p.penetrate : 0;
	}
	public static bool Walls(Item i) => i.useAmmo == 0 && through.Contains(i.shoot);

	/// <summary>First picture of some minions is only a sign that counts them, the creature itself is another one.</summary>
	public static int Looks(int proj) => proj switch { ProjectileID.StormTigerGem => ProjectileID.StormTigerTier1, ProjectileID.AbigailCounter => ProjectileID.AbigailMinion, _ => proj };
}

/// <summary>How a projectile meets its enemies: a row of slimes, a wall if it does not stop it, and the way through them.</summary>
internal class Flyby : Block
{
	private readonly int proj, hits, seed;
	private readonly bool walls, turned;
	private readonly List<string> text;
	private const float High = 44, S = .88f, L = 20.6f;
	public Flyby(Item i, int hits, bool walls, int seed, float w)
	{
		proj = i.shoot;
		this.hits = hits;
		this.walls = walls;
		this.seed = seed;
		turned = Flight.Of(i)?.aiStyle == ProjAIStyleID.Arrow;
		W = w;
		text = Fit(Told.Sentences(new[] { hits < 0 ? FargoGuide.T("GearEndless") : hits > 1 ? FargoGuide.T("GearHits", hits) : "", walls ? FargoGuide.T("GearWalls") : "" }), w, S);
		H = High + 6 + text.Count * L;
		Tilt = Lean(seed, .012f);
	}
	public override void Soon() => Main.instance.LoadProjectile(proj);
	public override void Draw(float x, float y)
	{
		bool seen = Book.Shot(proj) != null;
		float from = x + (seen ? 40 : 4), to = x + W - 6, mid = y + High * .55f;
		int n = hits < 0 ? 4 : hits == 0 ? 1 : Math.Min(hits, walls ? 3 : W > 215 ? 5 : 4);
		// more than there is place for: the number is written at the end
		string more = hits > n ? "×" + hits : null;
		if (more != null)
			to -= Book.Width(more, .85f) + 6;
		float wall = walls ? 34 : 0, step = (to - from - 26 - wall) / n;
		// broken line of the flight
		for (float q = from; q < to - 14; q += 11)
			Book.Line(new[] { new Vector2(q, mid + MathF.Sin(q * .05f + seed) * 1.2f), new Vector2(q + 6, mid + MathF.Sin(q * .05f + seed) * 1.2f) }, Book.Accent * .85f, 1.7f, seed, .2f);
		if (hits < 0 || hits == 0)
			Book.Arrow(to - 16, mid, to, mid, 0, Book.Accent * .85f, 1.7f, seed);
		else
			foreach (float s in new[] { -1f, 1 })
				Book.Line(new[] { new Vector2(to - 15, mid - 5 * s), new Vector2(to - 5, mid + 5 * s) }, Book.Accent, 1.8f, seed + (int)s, .3f);
		if (more != null)
			Book.Text(more, to + 2, mid - 10, .85f, Book.Accent);
		if (seen)
			Book.Shoot(proj, x + 18, mid, 34, 34, turned, 2);
		if (walls)
			for (int i = 0; i < 6; i++)
				Book.Cell(TileID.GrayBrick, 18 + i % 3 * 18, 18, from + 4 + i % 2 * 12, mid - 18 + i / 2 * 12, 12);
		for (int i = 0; i < n; i++)
			Book.Mob((i % 3) switch { 0 => NPCID.BlueSlime, 1 => NPCID.SandSlime, _ => NPCID.IceSlime }, from + wall + i * step + step / 2 - 13, mid - 14 + i * 3 % 4, 26, 24, max: 1, link: false);
		Text(text, x, y + High + 4, S, L, Book.Ink);
	}
}

/// <summary>A summoned helper: its picture and how much place it takes.</summary>
internal class Helper : Block
{
	private readonly int proj, seed;
	private readonly List<string> text;
	private readonly float box;
	private const float S = .90f, L = 21;
	public Helper(int proj, string text, int seed, float w)
	{
		this.proj = proj;
		this.seed = seed;
		W = w;
		box = Book.Shot(proj) == null ? 0 : 74;
		this.text = Fit(text, w - (box > 0 ? box + 12 : 0), S);
		H = Math.Max(box, this.text.Count * L) + 8;
		Tilt = Lean(seed, .014f);
	}
	public override void Soon() => Main.instance.LoadProjectile(proj);
	public override void Draw(float x, float y)
	{
		if (box > 0)
		{
			Book.Blot(x - 4, y, box + 8, box + 2, seed, .34f);
			Book.Shade(x + 12, y + box - 6, box - 22, 9, Book.Ink * .45f, seed);
			Book.Shoot(proj, x + box / 2, y + box / 2 - 2, box - 10, box - 14, false);
		}
		Text(text, x + (box > 0 ? box + 12 : 0), y + Math.Max(0, (box - text.Count * L) / 2), S, L, Book.Ink);
	}
}

// ---------------------------------------------------------------- modifiers

/// <summary>Which modifier is worth paying for.</summary>
internal static class Forge
{
	private delegate bool Multipliers(Item self, int prefix, out float damage, out float push, out float time, out float size, out float shot, out float mana, out int crit);
	private static Multipliers ask;
	private static bool broken;
	private static readonly Dictionary<int, string> best = new();
	private static string culture;

	/// <summary>Name of the best modifier and what it gives, or null.</summary>
	public static string Best(Item i)
	{
		if (broken || i.damage <= 0 || i.accessory || !i.CanHavePrefixes())
			return null;
		if (culture != Language.ActiveCulture.Name)
		{
			culture = Language.ActiveCulture.Name;
			best.Clear();
		}
		if (best.TryGetValue(i.type, out string s))
			return s;
		try
		{
			ask ??= (Multipliers)Delegate.CreateDelegate(typeof(Multipliers), null, typeof(Item).GetMethod("TryGetPrefixStatMultipliersForItem", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public));
			bool tool = i.pick + i.axe + i.hammer > 0, minion = i.CountsAsClass(DamageClass.Summon) && !i.CountsAsClass(DamageClass.SummonMeleeSpeed), held = i.channel;
			(float a, float b) top = (-1, 0);
			for (int p = 1; p < PrefixLoader.PrefixCount; p++)
			{
				if (!i.CanRollPrefix(p) || !ask(i, p, out float damage, out float push, out float time, out float size, out float shot, out float mana, out int crit))
					continue;
				float hit = damage * (minion ? 1 : (1 + (i.crit + 4 + crit) / 100f) / (1 + (i.crit + 4) / 100f));
				// a tool has to work fast, a weapon has to do as much damage in a second as possible, helpers do not care about the speed of the hand
				var mark = (tool ? 1 / time : minion || held ? hit : hit / time, (tool ? hit : 0) + push * .1f + size * .05f - mana * .02f + shot * .01f);
				if (mark.Item1 < top.a - .0001f || Math.Abs(mark.Item1 - top.a) <= .0001f && mark.Item2 <= top.b)
					continue;
				top = mark;
				var l = new List<string>();
				void Say(string k, float part)
				{
					int n = (int)MathF.Round(part * 100);
					if (n != 0)
						l.Add(FargoGuide.T("GearUp_" + k, (n > 0 ? "+" : "-") + Math.Abs(n)));
				}
				Say("damage", damage - 1);
				Say("time", 1 - time);
				Say("crit", crit / 100f);
				Say("size", size - 1);
				Say("shot", shot - 1);
				Say("push", push - 1);
				Say("mana", mana - 1);
				// drills have no speed of their own to improve
				s = l.Count == 0 ? null : FargoGuide.T(tool && time < 1 ? "GearBestTool" : "GearBest", Lang.prefix[p].Value, string.Join(", ", l));
			}
			// with a loss in damage, speed and everything else there is nothing to advise
			if (top.a <= 0)
				s = null;
		}
		catch (Exception e)
		{
			broken = true;
			ModContent.GetInstance<FargoGuide>().Logger.Warn("Modifiers: " + e.Message);
		}
		return best[i.type] = s;
	}

	/// <summary>The four strongest modifiers of an accessory. Eternity weakens some of them.</summary>
	public static List<(string, string)> Choice()
	{
		bool e = Progress.Eternity;
		var l = new List<(string, string)> { (Lang.prefix[PrefixID.Menacing].Value, FargoGuide.T("GearUp_damage", "+4")), (Lang.prefix[PrefixID.Lucky].Value, FargoGuide.T("GearUp_crit", "+4")) };
		l.Add((Lang.prefix[PrefixID.Warding].Value, FargoGuide.T("GearUp_defense", "+" + (!e ? 4 : !Main.hardMode ? 2 : NPC.downedMoonlord ? 4 : 3))));
		if (e)
			l.Add((Lang.prefix[PrefixID.Armored].Value, FargoGuide.T("GearUp_taken", "-3")));
		l.Add((Lang.prefix[PrefixID.Quick2].Value, FargoGuide.T("GearUp_run", "+4")));
		return l;
	}
}

/// <summary>The goblin who sells modifiers, and which one to ask for.</summary>
internal class Reforge : Block
{
	private readonly List<string> text;
	private readonly int seed;
	private const float Box = 50, S = .86f, L = 20;
	// the page is about the weapon: his cogwheels would be drawn beside every sword
	public override IEnumerable<int> Things => Array.Empty<int>();
	public override void Soon() => Measure.Fetch(-NPCID.GoblinTinkerer);
	public override IEnumerable<string> Topics => Array.Empty<string>();
	public Reforge(string text, int seed, float w)
	{
		this.seed = seed;
		W = w;
		this.text = Fit(text, w - Box - 6, S);
		H = Math.Max(Box + 4, this.text.Count * L) + 4;
		Tilt = Lean(seed, .014f);
	}
	public override void Draw(float x, float y)
	{
		Book.Mob(NPCID.GoblinTinkerer, x, y, Box, Box);
		Text(text, x + Box + 6, y + Math.Max(0, (Box - text.Count * L) / 2), S, L, Book.Ink);
	}
}

// ---------------------------------------------------------------- comparisons

/// <summary>
/// Things of one kind from the weakest to the strongest: picture, name, number and a stroke as long as the number is large.
/// Those that are exactly equal share one line. The thing the page is about is marked.
/// </summary>
internal class Ladder : Block
{
	/// <summary>Without a text the number is a price and is written with coins.</summary>
	internal class Rung { public int[] t; public float v; public string shown, note; public bool me; }
	private readonly List<Rung> l;
	private readonly List<(List<string> name, List<string> note, float y, float h, int[] also, string equal)> rows = new();
	private readonly List<string> cap;
	private readonly int seed;
	private readonly float top;
	/// <summary>There is enough place to write the remark beside the name.</summary>
	private readonly bool wide;
	private const float Box = 32, NS = .85f, NL = 19.5f, TS = .80f, TL = 17.6f, Left = Box + 9, Most = 400, Mini = 21;
	public override IEnumerable<int> Things => l.Select(q => q.t[0]);
	public override IEnumerable<string> Topics => Array.Empty<string>();
	public Ladder(List<Rung> all, string cap, int seed, float w)
	{
		this.seed = seed;
		l = all.ToList();
		W = w;
		// the same remark in every line says nothing
		if (l.Count > 1 && l.All(q => q.note == l[0].note))
			foreach (var q in l)
				q.note = null;
		// the remark stands beside the name only where the name keeps enough place
		wide = w > 320 && l.All(q => q.note == null || w - Left - Shown(q) - 24 - Book.Width(q.note, TS) >= Math.Max(130, Lang.GetItemNameValue(q.t[0]).Split(' ').Max(z => Book.Width(z, NS)) + 6));
		this.cap = Fit(cap, w, TS);
		while (true)
		{
			rows.Clear();
			float y = this.cap.Count * TL + (this.cap.Count > 0 ? 6 : 0);
			foreach (var q in l)
			{
				float room = w - Left - Shown(q) - 10, aside = wide && q.note != null ? Book.Width(q.note, TS) + 14 : 0;
				// where there is place, the equal ones stand beside the name as small pictures
				int fit = wide ? Math.Clamp((int)((room - aside - Book.Width(Lang.GetItemNameValue(q.t[0]), NS) - 8) / (Mini + 3)), 0, 7) : 0;
				var also = q.t.Length - 1 <= fit ? q.t.Skip(1).ToArray() : Array.Empty<int>();
				var name = Told.Name(also.Length > 0 ? q.t[..1] : q.t, room - aside, NS);
				var note = wide ? q.note == null ? new() : new List<string> { q.note } : Fit(q.note, w - Left, TS);
				float h = Math.Max(Box, name.Count * NL + 9 + (wide ? 0 : note.Count * TL)) + 6;
				rows.Add((name, note, y, h, also, Told.Equal(q.t)));
				y += h;
			}
			H = y;
			if (H <= Most || l.Count < 4)
				break;
			// the one farthest from this thing is left out
			int me = l.FindIndex(q => q.me);
			l.RemoveAt(me * 2 >= l.Count ? 0 : l.Count - 1);
		}
		top = Math.Max(.001f, l.Max(q => q.v));
		Tilt = Lean(seed, .008f);
	}
	private static float Shown(Rung q) => q.shown == null ? Told.PurseWidth((int)q.v, NS) : Book.Width(q.shown, NS);
	public override void Draw(float x, float y)
	{
		Text(cap, x, y, TS, TL, Book.Faded);
		for (int i = 0; i < l.Count; i++)
		{
			var q = l[i];
			var (name, note, dy, h, also, equal) = rows[i];
			float ry = y + dy, tx = x + Left, full = W - Left, sw = Shown(q);
			bool on = !q.me && Book.In(tx, ry, Book.Width(name[0], NS), name.Count * NL);
			if (q.me)
				Book.Blot(x - 8, ry - 5, W + 14, h + 4, seed, .55f);
			Book.Thing(q.t[0], x, ry, Box, Box, note: equal);
			for (int n = 0; n < also.Length; n++)
				Book.Thing(also[n], tx + Book.Width(name[0], NS) + 8 + n * (Mini + 3), ry - 2, Mini, Mini, tick: false);
			var c = on ? Book.Red : q.me ? Book.Ink : Book.Accent;
			Text(name, tx, ry - 1, NS, NL, c);
			if (q.shown == null)
				Told.Purse((int)q.v, x + W, ry - 1, NS, c);
			else
				Book.Text(q.shown, x + W - sw, ry - 1, NS, q.me ? Book.Ink : Book.Accent);
			float by = ry + name.Count * NL + 3, len = q.v <= 0 ? 0 : Math.Max(5, full * q.v / top);
			if (len > 0)
			{
				Book.Img(Book.Tex("Pixel"), tx, by - 2, len, 5, q.me ? Book.Accent * .85f : Book.Paint * .9f);
				Book.Line(new[] { new Vector2(tx - 1, by + 3.5f), new Vector2(tx + len + 1, by + 3) }, Book.Ink * .7f, 1.2f, seed + i, .4f);
				Book.Line(new[] { new Vector2(tx + len, by - 4), new Vector2(tx + len, by + 5) }, Book.Ink * .7f, 1.2f, seed + i + 3, .3f);
			}
			if (wide && note.Count > 0)
				Book.Text(note[0], x + W - sw - 14 - Book.Width(note[0], TS), ry, TS, Book.Faded);
			else
				Text(note, tx, by + 6, TS, TL, Book.Faded);
			if (on)
				Book.Lead(q.t[0]);
		}
	}
}

/// <summary>Kinds of things that differ by one number, and who stands near whom.</summary>
internal static class Ranks
{
	internal class Kind
	{
		public string Key;
		public Func<Item, bool> Is;
		public Func<Item, float> V;
		public Func<Item, string> Shown, Note = _ => null;
		/// <summary>Order, when the number alone does not decide.</summary>
		public Func<Item, float> By;
	}

	// ---- hooks
	/// <summary>Reach of the hooks of the game in dots: these numbers stand only in its code.</summary>
	private static float Reach(int proj) => proj switch
	{
		ProjectileID.Hook or ProjectileID.SlimeHook or ProjectileID.SquirrelHook => 300,
		ProjectileID.IvyWhip or ProjectileID.CandyCaneHook or ProjectileID.FishHook => 400,
		ProjectileID.DualHookBlue or ProjectileID.DualHookRed => 440,
		ProjectileID.Web => 375,
		ProjectileID.SkeletronHand => 350,
		ProjectileID.BatHook or ProjectileID.AntiGravityHook or ProjectileID.QueenSlimeHook => 500,
		ProjectileID.WoodHook or ProjectileID.ChristmasHook => 550,
		>= ProjectileID.LunarHookSolar and <= ProjectileID.LunarHookStardust => 550,
		ProjectileID.StaticHook => 600,
		>= ProjectileID.TendonHook and <= ProjectileID.WormHook => 480,
		>= ProjectileID.GemHookAmethyst and <= ProjectileID.GemHookDiamond => 300 + (proj - ProjectileID.GemHookAmethyst) * 30,
		ProjectileID.AmberHook => 420,
		_ => 0
	};
	internal class Hook { public float Reach, Out, Back, Pull; public int N; public bool Single; }
	private static readonly Dictionary<int, Hook> hooks = new();
	public static Hook HookOf(Item i)
	{
		if (i.shoot <= 0 || !Main.projHook[i.shoot])
			return null;
		if (hooks.TryGetValue(i.type, out var h))
			return h;
		int t = i.shoot;
		var p = ContentSamples.ProjectilesByType[t];
		h = new Hook { Reach = Reach(t), Out = i.shootSpeed * (1 + p.extraUpdates), Single = ProjectileID.Sets.SingleGrappleHook[t], N = 3, Back = 11, Pull = 11 };
		if (t is ProjectileID.FishHook or ProjectileID.SkeletronHand) h.N = 2;
		// the second one may fly while the first one holds, but they never hold together
		if (t is ProjectileID.DualHookBlue or ProjectileID.StaticHook) h.N = 1;
		if (t == ProjectileID.Web) h.N = 8;
		if (t == ProjectileID.LunarHookSolar) h.N = 4;
		h.Back = t switch
		{
			ProjectileID.IvyWhip or ProjectileID.AmberHook => 15,
			ProjectileID.DualHookBlue or ProjectileID.ChristmasHook => 17,
			ProjectileID.BatHook or ProjectileID.AntiGravityHook => 20,
			ProjectileID.WoodHook => 22,
			>= ProjectileID.GemHookAmethyst and <= ProjectileID.GemHookDiamond => 11 + (t - ProjectileID.GemHookAmethyst) * .75f,
			>= ProjectileID.TendonHook and <= ProjectileID.WormHook => 18,
			ProjectileID.LunarHookSolar or ProjectileID.StaticHook => 24,
			_ => 11
		};
		h.Pull = t switch { ProjectileID.BatHook => 14, ProjectileID.ThornHook => 12, ProjectileID.LunarHookSolar => 16, ProjectileID.StaticHook => 6, ProjectileID.QueenSlimeHook => 0, _ => 11 };
		if (p.ModProjectile is { } m)
			try
			{
				h.Reach = m.GrappleRange();
				m.NumGrappleHooks(Main.LocalPlayer, ref h.N);
				m.GrappleRetreatSpeed(Main.LocalPlayer, ref h.Back);
				m.GrapplePullSpeed(Main.LocalPlayer, ref h.Pull);
			}
			catch { h.Reach = 0; }
		if (h.Single)
			h.N = 1;
		return hooks[i.type] = h.Reach > 0 ? h : null;
	}

	// ---- mounts
	public static Mount.MountData MountOf(Item i) => i.mountType >= 0 && i.mountType < Mount.mounts.Length ? Mount.mounts[i.mountType] : null;
	/// <summary>Fastest way over the ground or, if it flies all the time, through the air.</summary>
	public static float Pace(int t, Mount.MountData m) => t switch { MountID.Bee => 6, MountID.CuteFishron => 7.75f, MountID.PirateShip => 7, _ => Math.Max(m.runSpeed, m.dashSpeed) };
	/// <summary>Ticks in the air, -1 without a limit.</summary>
	public static int Air(int t, Mount.MountData m) => t is MountID.UFO or MountID.Drill or MountID.CuteFishron or MountID.WitchBroom or MountID.PirateShip ? -1 : t is MountID.DarkMageBook or MountID.LavaShark || m.flightTimeMax <= 0 ? 0 : m.flightTimeMax + (m.usesHover ? m.fatigueMax : 0) is var n && n > 20000 ? -1 : n;

	// ---- ore and bars
	private static int Power(int tile) => TileLoader.GetTile(tile) is { } m ? m.MinPick : tile switch
	{
		TileID.Meteorite => 50,
		TileID.Demonite or TileID.Crimtane => 55,
		TileID.Hellstone => 65,
		TileID.Cobalt or TileID.Palladium => 100,
		TileID.Mythril or TileID.Orichalcum => 110,
		TileID.Adamantite or TileID.Titanium => 150,
		TileID.Chlorophyte => 200,
		_ => 0
	};
	private static readonly Dictionary<int, (int armor, int pick)> bars = new();
	/// <summary>The strongest set of armor and the strongest pickaxe that are made of this bar.</summary>
	private static (int armor, int pick) Bar(int type)
	{
		if (bars.TryGetValue(type, out var r))
			return r;
		// no other bars in the recipe, and the things of mods are not counted for the bars of the game: they need much more than the bar
		static bool Mostly(int t, int bar) => (t < ItemID.Count) == (bar < ItemID.Count) && GuideData.Recipes(t).Any(q => q.requiredItem.Any(z => z.type == bar) && q.requiredItem.Count(z => z.createTile == TileID.MetalBars) == 1);
		foreach (int t in GuideData.AllUses(type))
		{
			var i = ContentSamples.ItemsByType[t];
			if (i.pick > r.pick && Mostly(t, type))
				r.pick = i.pick;
			if (i.bodySlot > 0 && i.defense > 0 && Mostly(t, type))
				foreach (var s in Suits.Of(t))
					if (s.All(q => q > 0 && Mostly(q, type)))
						r.armor = Math.Max(r.armor, s.Sum(q => ContentSamples.ItemsByType[q].defense) + Suits.Bonus(s).plus);
		}
		return bars[type] = r;
	}

	private static readonly HashSet<int> gems = new() { ItemID.Amethyst, ItemID.Topaz, ItemID.Sapphire, ItemID.Emerald, ItemID.Ruby, ItemID.Diamond, ItemID.Amber };
	private static bool Food(Item i) => i.buffType > 0 && i.consumable && BuffID.Sets.IsWellFed[i.buffType];
	private static string Works(Item i) => Told.Many("GearBites", 60f / Math.Max(1, i.useTime));
	private static Kind Shells(string key, int ammo) => new() { Key = key, Is = i => i.ammo == ammo && i.damage > 0, V = i => i.damage, Shown = i => i.damage.ToString(), Note = i => Flight.Hits(i) is var n && n < 0 ? FargoGuide.T("GearAll") : n > 1 ? FargoGuide.T("GearUpTo", n) : null };

	private static readonly Kind[] kinds =
	{
		new() { Key = "Hook", Is = i => HookOf(i) != null, V = i => HookOf(i).Reach / 16, Shown = i => Told.Many("GearBlock", HookOf(i).Reach / 16), Note = i => FargoGuide.T("GearHolds", HookOf(i).N) + (HookOf(i).Pull > 0 ? ", " + FargoGuide.T("GearPull", Told.Num(Told.Blocks(HookOf(i).Pull), "0")) : "") },
		new() { Key = "Wing", Is = i => i.wingSlot > 0 && i.accessory && Wings(i).FlyTime > 0, V = i => Wings(i).FlyTime / 60f, Shown = i => FargoGuide.T("GearSec", Told.Num(Wings(i).FlyTime / 60f)), Note = i => Told.Many("GearSpeed", MathF.Round(Told.Blocks(Wings(i).AccRunSpeedOverride))) + (Wings(i).HasDownHoverStats ? ", " + FargoGuide.T("GearHover") : "") },
		new() { Key = "Mount", Is = i => MountOf(i) is { Minecart: false } m && Pace(i.mountType, m) > 0, V = i => Told.Blocks(Pace(i.mountType, MountOf(i))), Shown = i => Told.Num(Told.Blocks(Pace(i.mountType, MountOf(i))), "0"), Note = i => Air(i.mountType, MountOf(i)) is var n && n < 0 ? FargoGuide.T("GearFlies") : n > 0 ? FargoGuide.T("GearFliesFor", Told.Num(n / 60f, "0")) : null },
		new() { Key = "Pick", Is = i => i.pick > 0, V = i => i.pick, Shown = i => i.pick + "%", Note = Works },
		new() { Key = "Axe", Is = i => i.axe > 0 && i.pick <= 0, V = i => i.axe * 5, Shown = i => i.axe * 5 + "%", Note = Works },
		new() { Key = "Hammer", Is = i => i.hammer > 0 && i.pick <= 0 && i.axe <= 0, V = i => i.hammer, Shown = i => i.hammer + "%", Note = Works },
		new() { Key = "Pole", Is = i => i.fishingPole > 0, V = i => i.fishingPole, Shown = i => i.fishingPole + "%" },
		new() { Key = "Bait", Is = i => i.bait > 0, V = i => i.bait, Shown = i => i.bait + "%" },
		new() { Key = "Heal", Is = i => i.healLife > 0 && i.consumable, V = i => i.healLife, Shown = i => i.healLife.ToString() },
		new() { Key = "Mana", Is = i => i.healMana > 0 && i.healLife <= 0 && i.consumable, V = i => i.healMana, Shown = i => i.healMana.ToString() },
		new() { Key = "Food", Is = Food, V = i => i.buffTime / 3600f, Shown = i => FargoGuide.T("GearMin", Told.Num(i.buffTime / 3600f)), Note = i => Lang.GetBuffName(i.buffType), By = i => i.buffType * 10000 + i.buffTime / 60f },
		new() { Key = "Bar", Is = i => i.createTile == TileID.MetalBars && Bar(i.type).armor > 0, V = i => Bar(i.type).armor, Shown = i => Bar(i.type).armor.ToString(), Note = i => Bar(i.type).pick > 0 ? FargoGuide.T("GearPick", Bar(i.type).pick) : null },
		new() { Key = "Ore", Is = i => i.createTile >= 0 && TileID.Sets.Ore[i.createTile], V = i => Power(i.createTile), Shown = i => Power(i.createTile) is var n && n > 0 ? n + "%" : FargoGuide.T("GearAny") },
		new() { Key = "Gem", Is = i => gems.Contains(i.type), V = i => i.value / 5, Shown = _ => null },
		Shells("Arrow", AmmoID.Arrow),
		Shells("Bullet", AmmoID.Bullet),
		Shells("Dart", AmmoID.Dart),
		Shells("Rocket", AmmoID.Rocket),
	};

	public static Terraria.DataStructures.WingStats Wings(Item i) => i.wingSlot < ArmorIDs.Wing.Sets.Stats.Length ? ArmorIDs.Wing.Sets.Stats[i.wingSlot] : default;

	private static readonly Dictionary<int, Kind> kindOf = new();
	public static Kind Of(int type)
	{
		if (kindOf.TryGetValue(type, out var k))
			return k;
		var i = ContentSamples.ItemsByType[type];
		try { k = kinds.FirstOrDefault(q => q.Is(i)); }
		catch { k = null; }
		return kindOf[type] = k;
	}

	private static readonly Dictionary<string, List<List<int>>> groups = new();
	/// <summary>Those near this thing, from weak to strong. Equal ones are one line.</summary>
	public static List<Ladder.Rung> Near(int type)
	{
		if (Of(type) is not { } k)
			return new();
		string key = k.Key + Language.ActiveCulture.Name;
		if (!groups.TryGetValue(key, out var all))
			groups[key] = all = ContentSamples.ItemsByType.Values.Where(i => !Told.Fake(i) && Of(i.type) == k).DistinctBy(i => i.type).GroupBy(i => (k.By?.Invoke(i) ?? k.V(i), k.Shown(i), k.Note(i))).OrderBy(g => g.Key.Item1).ThenBy(g => g.Min(i => i.rare)).ThenBy(g => g.Key.Item3).Select(g => g.OrderBy(i => i.type).Select(i => i.type).ToList()).ToList();
		int me = all.FindIndex(g => g.Contains(type));
		if (me < 0 || all.Count < 2)
			return new();
		int most = all.Any(g => k.Note(ContentSamples.ItemsByType[g[0]]) != null) ? 6 : 7, from = Math.Clamp(me - most / 2, 0, Math.Max(0, all.Count - most));
		return all.Skip(from).Take(most).Select(g =>
		{
			bool mine = g.Contains(type);
			var i = ContentSamples.ItemsByType[mine ? type : g[0]];
			return new Ladder.Rung { t = g.Where(t => t != i.type).Prepend(i.type).ToArray(), v = k.V(i), shown = k.Shown(i), note = k.Note(i), me = mine };
		}).ToList();
	}
}

/// <summary>The mount itself as it stands in the game.</summary>
internal class Steed : Block
{
	private readonly int mount, seed;
	public Steed(int mount, int seed, float w)
	{
		this.mount = mount;
		this.seed = seed;
		W = w;
		H = 118;
	}
	public static bool Seen(int mount)
	{
		var m = Mount.mounts[mount];
		return m.textureWidth > 8 && m.textureHeight > 8 && m.totalFrames > 0 && (m.backTexture?.Value ?? m.frontTexture?.Value) != null;
	}
	public override void Draw(float x, float y)
	{
		var m = Mount.mounts[mount];
		Book.Blot(x + W * .08f, y - 2, W * .84f, H, seed, .42f);
		Book.Shade(x + W * .24f, y + H - 13, W * .52f, 10, Book.Ink * .45f, seed);
		bool first = true;
		foreach (var a in new[] { m.backTexture, m.backTextureExtra, m.frontTexture, m.frontTextureExtra })
		{
			if (a == null || a == ReLogic.Content.Asset<Texture2D>.Empty || a.Width() != m.textureWidth || a == m.frontTexture && a == m.backTexture && !first)
				continue;
			int h = m.textureHeight / m.totalFrames, n = Math.Clamp(m.standingFrameStart, 0, m.totalFrames - 1);
			if (a.Height() < h * (n + 1))
				continue;
			Book.Pixels(Measure.Ready(a), new Rectangle(0, n * h, m.textureWidth, h), x + W / 2, y + H / 2 - 4, W * .8f, H - 14, 2.5f, null, first);
			first = false;
		}
	}
}

internal static partial class Pages
{
	private static readonly float[] ladderW = { 212, 240, 270, 360, 424 };

	static partial void ItemGear(int type)
	{
		var i = ContentSamples.ItemsByType[type];
		int seed = note;
		note += 24;
		if (new Values(type, 200).Bare)
			Place(w => new Passport(type, w), 200, 230, 300);
		if (!i.accessory && (i.headSlot > 0 || i.bodySlot > 0 || i.legSlot > 0))
			Wardrobe(type, seed);
		Missile(i, seed);
		if (Forge.Best(i) is { } best)
			Place(w => new Reforge(best, seed + 5, w), 206, 230, 262);
		if (Ranks.HookOf(i) is { } hook)
			Grapple(i, hook, seed);
		if (i.wingSlot > 0 && i.accessory && Ranks.Wings(i) is { FlyTime: > 0 } wing)
		{
			var l = new List<(string, string)> { (FargoGuide.T("GearUpTime"), FargoGuide.T("GearSec", Told.Num(wing.FlyTime / 60f))), (FargoGuide.T("GearAir"), Told.Num(Told.Blocks(wing.AccRunSpeedOverride), "0")) };
			if (wing.HasDownHoverStats)
				l.Add((FargoGuide.T("GearHoverPace"), Told.Num(Told.Blocks(wing.DownHoverSpeedOverride), "0")));
			Head("GearFlight", w => new Lines(l, FargoGuide.T("GearPace") + " " + FargoGuide.T("GearWingText") + (wing.HasDownHoverStats ? " " + FargoGuide.T("GearHoverText") : ""), seed + 6, w), 216, 240, 270);
		}
		if (Ranks.MountOf(i) is { } ride)
			Ride(i, ride, seed);
		if (Ranks.Of(type) is { } kind && Ranks.Near(type) is { Count: > 1 } near)
			Head("GearBy" + kind.Key, w => new Ladder(near, FargoGuide.T("GearCap" + kind.Key), seed + 8, w), ladderW);
		Relatives(i, seed);
	}

	/// <summary>Armor: the whole set on the character, its bonus and what else fits to it. Clothes: how they look.</summary>
	private static void Wardrobe(int type, int seed)
	{
		var all = Suits.Of(type);
		if (all.Count == 0)
		{
			var look = Suits.Costume(type);
			Head("GearLook", w => new Suit(look, type, null, seed, w), 310, 340, 424);
			return;
		}
		var set = all[0];
		var (bonus, plus) = Suits.Bonus(set);
		int sum = set.Sum(t => t > 0 ? ContentSamples.ItemsByType[t].defense : 0) + plus;
		Head("GearSet", w => new Suit(set, type, sum > 0 ? FargoGuide.T("GearSum", sum) : null, seed, w), 360, 395, 424);
		if (bonus.Length > 0)
		{
			// a set with several helmets gives something else with each of them
			var odd = all.Skip(1).FirstOrDefault(s => Suits.Bonus(s).text != bonus && Enumerable.Range(0, 3).Count(n => s[n] != set[n]) == 1);
			string text = odd == null ? bonus : FargoGuide.T("GearWith", Lang.GetItemNameValue(set[Enumerable.Range(0, 3).First(n => odd[n] != set[n])]), bonus);
			Head("GearBonus", w => new TextBlock(text, .92f, Book.Ink, w), 200, 230, 270, 330, 424);
		}
		// the same place in the set may be taken by another piece
		var other = new List<(int slot, int type, string text)>();
		foreach (var s in all.Skip(1))
		{
			var d = Enumerable.Range(0, 3).Where(n => s[n] != set[n]).ToList();
			if (d.Count != 1 || s[d[0]] == type)
				continue;
			int t = s[d[0]], old = set[d[0]];
			var i = ContentSamples.ItemsByType[t];
			string gives = Suits.Bonus(s).text, text = (i.defense > 0 ? FargoGuide.T("Defense", i.defense) + ". " : "") + Told.About(t);
			if (gives == bonus && text == (ContentSamples.ItemsByType[old].defense > 0 ? FargoGuide.T("Defense", ContentSamples.ItemsByType[old].defense) + ". " : "") + Told.About(old))
				text = FargoGuide.T("GearSame");
			else if (gives != bonus && gives.Length > 0)
				text += (text.Length > 0 ? " " : "") + FargoGuide.T("GearGives", gives);
			other.Add((d[0], t, text));
		}
		var rows = other.GroupBy(q => (q.slot, q.text)).Take(8).ToList();
		// with many mods the words may get long, the list still has to fit on one page
		while (rows.Count > 1 && new Grid(rows.Select((g, n) => (Func<float, Block>)(q => new Kin(g.Select(z => z.type).ToArray(), g.Key.text, seed + 10 + n, q))), 424).H > 400)
			rows.RemoveAt(rows.Count - 1);
		if (rows.Count > 0)
			Head("GearOther", w => new Grid(rows.Select((g, n) => (Func<float, Block>)(q => new Kin(g.Select(z => z.type).ToArray(), g.Key.text, seed + 10 + n, q))), w), rows.Count > 2 ? new[] { 424f } : new[] { 206f, 230, 270 });
	}

	/// <summary>What flies out of it or who comes when it is used.</summary>
	private static void Missile(Item i, int seed)
	{
		if (Flight.Of(i) is not { } p)
			return;
		if (Flight.Summoned(i, p))
		{
			string text = i.sentry || p.sentry ? FargoGuide.T("GearSentry", Told.Many("GearMinutes", MathF.Round(Math.Max(1, p.timeLeft / 3600f)))) : i.type == ItemID.StardustDragonStaff ? FargoGuide.T("GearDragon") : i.type == ItemID.OpticStaff ? FargoGuide.T("GearMinionPair") : p.minionSlots == 1 ? FargoGuide.T("GearMinion") : FargoGuide.T("GearMinionPart", Told.Num(p.minionSlots, "0.##"));
			Head(i.sentry || p.sentry ? "GearTurret" : "GearHelper", w => new Helper(Flight.Looks(p.type), text, seed + 1, w), 206, 230, 262);
			return;
		}
		int hits = Flight.Hits(i);
		bool walls = Flight.Walls(i);
		if (hits != 0 || walls)
			Head("GearShot", w => new Flyby(i, hits, walls, seed + 1, w), 206, 224, 250);
	}

	private static void Grapple(Item i, Ranks.Hook h, int seed)
	{
		var l = new List<(string, string)> { (FargoGuide.T("GearReach"), Told.Many("GearBlock", h.Reach / 16)), (FargoGuide.T("GearAtOnce"), h.N.ToString()), (FargoGuide.T("GearOut"), Told.Num(Told.Blocks(h.Out), "0")), (FargoGuide.T("GearBack"), Told.Num(Told.Blocks(h.Back), "0")) };
		if (h.Pull > 0)
			l.Add((FargoGuide.T("GearDrag"), Told.Num(Told.Blocks(h.Pull), "0")));
		string own = i.shoot switch { ProjectileID.QueenSlimeHook => "GearHookJump", ProjectileID.StaticHook => "GearHookStatic", ProjectileID.DualHookBlue => "GearHookTwo", ProjectileID.SquirrelHook => "GearHookTree", ProjectileID.AntiGravityHook => "GearHookFree", _ => null };
		string text = FargoGuide.T("GearPace") + (h.N > 1 ? " " + FargoGuide.T("GearHookMany") : h.Single ? " " + FargoGuide.T("GearHookOne") : "") + (own != null ? " " + FargoGuide.T(own) : "");
		Head("GearHookStats", w => new Lines(l, text, seed + 6, w), 216, 240, 270);
	}

	private static void Ride(Item i, Mount.MountData m, int seed)
	{
		int t = i.mountType;
		var l = new List<(string, string)>();
		float pace = Ranks.Pace(t, m);
		if (m.Minecart)
		{
			l.Add((FargoGuide.T("GearRun"), Told.Num(Told.Blocks(pace))));
			l.Add((FargoGuide.T("GearRailKit"), Told.Num(Told.Blocks(m.MinecartUpgradeRunSpeed), "0")));
			l.Add((FargoGuide.T("GearRailWood"), Told.Num(Told.Blocks(Mount.mounts[MountID.MinecartWood].runSpeed))));
		}
		else
		{
			int air = Ranks.Air(t, m);
			float walk = Math.Max(m.runSpeed, m.dashSpeed);
			// some of them are clumsy on the ground and fast in the air
			if (pace > walk + .5f)
				l.Add((FargoGuide.T("GearWalk"), Told.Num(Told.Blocks(walk), "0")));
			l.Add((FargoGuide.T(air != 0 && pace > walk + .5f || air < 0 ? "GearFly" : "GearRun"), Told.Num(Told.Blocks(pace), "0")));
			if (m.swimSpeed > walk + .5f)
				l.Add((FargoGuide.T("GearSwim"), Told.Num(Told.Blocks(m.swimSpeed), "0")));
			if (air != 0)
				l.Add((FargoGuide.T("GearInAir"), air < 0 ? FargoGuide.T("GearForever") : FargoGuide.T("GearSec", Told.Num(air / 60f, "0"))));
			else if (t is not (MountID.Slime or MountID.Turtle or MountID.PogoStick or MountID.Santank or MountID.DarkMageBook or MountID.LavaShark) && m.jumpHeight > 0 && t < MountID.Count)
				l.Add((FargoGuide.T("GearJump"), Told.Many("GearBlock", (int)((m.jumpHeight * m.jumpSpeed + m.jumpSpeed * m.jumpSpeed / .8f - m.jumpSpeed / 2) / 16))));
			float fall = air != 0 && t != MountID.DarkMageBook || t == MountID.Bunny ? 0 : m.fallDamage;
			if (fall < 1)
				l.Add((FargoGuide.T("GearFall"), fall <= 0 ? FargoGuide.T("GearNoFall") : (int)MathF.Round(fall * 100) + "%"));
		}
		bool seen = false;
		try { seen = Steed.Seen(t); }
		catch { }
		Block Numbers(float w) => new Lines(l, FargoGuide.T("GearPace") + (m.Minecart ? " " + FargoGuide.T("GearRailText", Lang.GetItemNameValue(ItemID.MinecartPowerup)) : ""), seed + 6, w);
		Head(m.Minecart ? "GearCart" : "GearMount", w => seen ? new Pile(new[] { new Steed(t, seed + 7, w), Numbers(w) }, 8) : Numbers(w), 216, 240, 270);
	}

	private static readonly (int type, string key)[] keys = { (ItemID.GoldenKey, "Gold"), (ItemID.ShadowKey, "Shadow"), (ItemID.NightKey, "Night"), (ItemID.LightKey, "Light"), (ItemID.TempleKey, "Temple"), (ItemID.JungleKey, "Biome"), (ItemID.CorruptionKey, "Biome"), (ItemID.CrimsonKey, "Biome"), (ItemID.HallowedKey, "Biome"), (ItemID.FrozenKey, "Biome"), (ItemID.DungeonDesertKey, "Biome") };

	/// <summary>Things of the same kind without a number: keys, flasks, crates.</summary>
	private static void Relatives(Item i, int seed)
	{
		int type = i.type;
		void Show(string head, List<(int[] t, string text)> l)
		{
			if (l.Count > 0)
				Head(head, w => new Grid(l.Select((q, n) => (Func<float, Block>)(z => new Kin(q.t, q.text, seed + 14 + n, z))), w), l.Count > 2 ? new[] { 424f } : new[] { 206f, 230 });
		}
		if (keys.Any(k => k.type == type))
			Show("GearKeys", keys.Where(k => k.type != type).GroupBy(k => k.key).Select(g => (g.Select(k => k.type).ToArray(), FargoGuide.T("GearKey" + g.Key))).ToList());
		else if (i.buffType > 0 && BuffID.Sets.IsAFlaskBuff[i.buffType])
			Show("GearFlasks", ContentSamples.ItemsByType.Values.Where(q => q.type != type && q.buffType > 0 && q.consumable && BuffID.Sets.IsAFlaskBuff[q.buffType] && !Told.Fake(q)).DistinctBy(q => q.buffType).Take(9).Select(q => (new[] { q.type }, Told.Sentences(new[] { Info.Clean(Lang.GetBuffDescription(q.buffType)) }))).ToList());
		else if (ItemID.Sets.IsFishingCrate[type])
		{
			bool hard = ItemID.Sets.IsFishingCrateHardmode[type];
			var l = ContentSamples.ItemsByType.Values.Where(q => q.type != type && ItemID.Sets.IsFishingCrate[q.type] && ItemID.Sets.IsFishingCrateHardmode[q.type] == hard && !Told.Fake(q)).Select(q => (new[] { q.type }, (string)null)).ToList();
			if (l.Count > 0)
				Heap(l, 46, hard ? "GearCratesHard" : "GearCrates");
		}
	}
}
