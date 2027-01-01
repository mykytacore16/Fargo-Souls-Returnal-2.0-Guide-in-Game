using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>Where a thing comes from, in words: checked by hand, the game itself does not know it.</summary>
internal class Origin
{
	/// <summary>k: fish, shop, boss, event, mob, chest, world, craft. p: place. b: chapters of the bosses it depends on. pick: power of the pickaxe.</summary>
	public string k, p;
	public string[] t, b;
	public int pick;
	public string Text => t == null || t.Length < 2 ? "" : t[FargoGuide.Russian ? 0 : 1];

	private static Dictionary<int, Origin> all = new();
	/// <summary>It lies, grows or swims somewhere: the bosses without whom the place stays closed, null when this is not known about the thing.</summary>
	public static string[] Found(int type) => all.TryGetValue(type, out var o) && o.k is ("fish" or "world" or "chest") ? o.b ?? Array.Empty<string>() : null;
	public static void Load(Mod mod)
	{
		all = new();
		if (!mod.FileExists("Assets/src.json"))
			return;
		foreach (var (id, o) in System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, Origin>>(mod.GetFileBytes("Assets/src.json"), new System.Text.Json.JsonSerializerOptions { IncludeFields = true }))
			if (GuideData.Item(id) is > 0 and var type)
				all[type] = o;
		Groups(mod);
	}

	/// <summary>Things that come from the same place in the same way: fish, rewards, furniture of the Dungeon. A place written for one of them alone counts more.</summary>
	private class Group : Origin
	{
		public int[] i = Array.Empty<int>();
		/// <summary>Paintings and other things known only by their tile and their number on its sheet.</summary>
		public Dictionary<string, int[]> s;
		/// <summary>Clothes that a mod gives to the people who made it.</summary>
		public string m;
	}
	private static void Groups(Mod mod)
	{
		if (!mod.FileExists("Assets/found.json"))
			return;
		var l = System.Text.Json.JsonSerializer.Deserialize<List<Group>>(mod.GetFileBytes("Assets/found.json"), new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
		foreach (var g in l)
			foreach (int t in g.i)
				all.TryAdd(t, g);
		foreach (var item in ContentSamples.ItemsByType.Values)
		{
			if (item.type > 0 && item.type < ItemID.Count && item.createTile >= 0 && l.Find(g => g.s != null && g.s.TryGetValue(item.createTile.ToString(), out var n) && n.Contains(item.placeStyle)) is { } hung)
				all.TryAdd(item.type, hung);
			if (item.ModItem is { } made && l.Find(g => g.m == made.Mod.Name) is { } gift && made.GetType().Namespace is { } from && (from.Contains("Patreon") || from.Contains("Developer")))
				all.TryAdd(item.type, gift);
		}
	}
	public static Origin Of(int type) => all.GetValueOrDefault(type);
}

/// <summary>How a thing works and what is worth knowing about it, written by hand.</summary>
internal class About
{
	public string[] a;
	public string[][] n;
	private static Dictionary<int, About> all = new();
	public static void Load(Mod mod)
	{
		all = new();
		if (!mod.FileExists("Assets/about.json"))
			return;
		foreach (var (id, o) in System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, About>>(mod.GetFileBytes("Assets/about.json"), new System.Text.Json.JsonSerializerOptions { IncludeFields = true }))
			if (GuideData.Item(id) is > 0 and var type)
				all[type] = o;
	}
	public static About Of(int type) => all.GetValueOrDefault(type);
}

/// <summary>Numbers of a thing, line by line, as the game itself counts them, and a modest line with its rarity, stack and number under them.</summary>
internal class Values : Lines
{
	private readonly Passport pass;
	/// <summary>Nothing but the last line can be said about this thing.</summary>
	public bool Bare => l.Count == 0;
	public new int Count => Bare ? 0 : l.Count + 1;
	public Values(int type, float w)
	{
		seed = type;
		var i = ContentSamples.ItemsByType[type];
		var p = Flight.Of(i);
		void Add(string k, string v) => l.Add((FargoGuide.T(k), v));
		string Num(float f) => Told.Num(f);
		bool tool = i.pick + i.axe + i.hammer > 0;
		if (i.damage > 0)
		{
			bool helper = i.CountsAsClass(DamageClass.Summon) && !i.CountsAsClass(DamageClass.SummonMeleeSpeed);
			Add("V_damage", i.damage.ToString());
			if (!helper && !tool && i.useAnimation > 0 && i.ammo == 0 && !i.accessory)
				Pace(i, p, Add);
			if (!helper && i.ammo == 0)
				Add("V_crit", i.crit + 4 + "%");
			if (i.knockBack > 0)
				Add("V_push", Num(i.knockBack));
			if (i.ArmorPenetration + (p?.ArmorPenetration ?? 0) is > 0 and var through)
				Add("GearV_pierce", through.ToString());
			// only what flies by itself: with ammunition the speeds of both are added
			if (!helper && p != null && i.useAmmo == 0 && i.ammo == 0 && i.shootSpeed > 0 && !i.channel && !tool && !i.accessory && Flight.Flies(p))
				Add("GearV_fly", Told.Num(Told.Blocks(i.shootSpeed) * (1 + p.extraUpdates), "0"));
		}
		if (i.mana > 0)
			Add("V_mana", i.mana.ToString());
		if (i.useAmmo > 0 && Lang.GetItemNameValue(i.useAmmo) is { Length: > 0 } ammo)
			Add("V_ammo", i.useAmmo == AmmoID.Arrow ? FargoGuide.T("Arrows") : i.useAmmo == AmmoID.Bullet ? FargoGuide.T("Bullets") : i.useAmmo == AmmoID.Rocket ? FargoGuide.T("Rockets") : i.useAmmo == AmmoID.Dart ? FargoGuide.T("Darts") : ammo);
		if (i.pick > 0) Add("V_pick", i.pick + "%");
		if (i.axe > 0) Add("V_axe", i.axe * 5 + "%");
		if (i.hammer > 0) Add("V_hammer", i.hammer + "%");
		// the second number of a tool: how often it bites, not how often it is swung
		if (tool && i.useTime > 0) Add("V_speed", Num(60f / i.useTime));
		if (i.tileBoost != 0) Add("GearV_reach", (i.tileBoost > 0 ? "+" : "") + Told.Many("GearBlock", i.tileBoost));
		if (i.defense > 0) Add("V_defense", i.defense.ToString());
		if (i.fishingPole > 0) Add("V_fishing", i.fishingPole + "%");
		if (i.bait > 0) Add("V_bait", i.bait + "%");
		if (i.healLife > 0) Add("V_heal", i.healLife.ToString());
		if (i.healMana > 0) Add("V_healmana", i.healMana.ToString());
		if (i.potion && i.healLife > 0) Add("GearV_rest", (type == ItemID.RestorationPotion ? Item.restorationDelay : type == ItemID.Mushroom ? Item.mushroomDelay : Item.potionDelay) / 60 + "");
		if (i.buffTime > 0 && i.buffType > 0 && i.consumable)
			if (i.buffTime >= 3600) Add("V_lasts", Num(i.buffTime / 3600f));
			else Add("GearV_seconds", Num(i.buffTime / 60f));
		if (i.value >= 5 && !i.IsACoin)
		{
			price = i.value / 5;
			Add("V_sell", null);
		}
		pass = new Passport(type, w);
		Close(null, w);
		H += 5 + pass.H;
	}

	/// <summary>How often it hits. Several shots of one use, a bolt that comes more seldom than the blade: the game keeps two times for every weapon.</summary>
	private static void Pace(Item i, Projectile p, Action<string, string> add)
	{
		// it flies and comes back or hangs on a string: the time of the hand says nothing
		if (i.channel || p != null && p.aiStyle is ProjAIStyleID.Boomerang or ProjAIStyleID.Harpoon or ProjAIStyleID.Flail or ProjAIStyleID.Flairon or ProjAIStyleID.Yoyo or ProjAIStyleID.RainCloud or ProjAIStyleID.CursedFlameWall)
			return;
		float cycle = i.useAnimation + i.reuseDelay;
		int shots = i.shoot > 0 && i.useTime > 0 && i.useTime < i.useAnimation ? i.useLimitPerAnimation ?? (i.useAnimation + i.useTime - 1) / i.useTime : 1;
		bool blade = i.CountsAsClass(DamageClass.Melee) || i.CountsAsClass(DamageClass.SummonMeleeSpeed);
		add(blade ? "V_speed" : "GearV_shots", Told.Num(60f * (blade ? 1 : shots) / cycle));
		if (shots > 1)
			add("GearV_burst", shots.ToString());
		if (i.shoot > 0 && i.useTime > i.useAnimation + 1)
			add("GearV_every", FargoGuide.T("GearSec", Told.Num(i.useTime / 60f, "0.##")));
	}

	public override void Draw(float x, float y)
	{
		base.Draw(x, y);
		pass.Draw(x, y + H - pass.H);
	}
}

/// <summary>Short remarks, each with a mark of the pen before it.</summary>
internal class Remarks : Block
{
	private readonly List<List<string>> l;
	private readonly int seed;
	private const float S = .90f, L = 21;
	public Remarks(IEnumerable<string> all, int seed, float w)
	{
		this.seed = seed;
		W = w;
		l = all.Select(t => Fit(t, w - 24, S)).ToList();
		H = l.Sum(q => q.Count * L + 7) - 4;
		Tilt = Lean(seed, .010f);
	}
	public override void Draw(float x, float y)
	{
		for (int i = 0; i < l.Count; i++)
		{
			Book.Line(new[] { new Vector2(x + 2, y + 11), new Vector2(x + 7, y + 16), new Vector2(x + 16, y + 4) }, Book.Accent, 2, seed + i, .5f);
			Text(l[i], x + 24, y, S, L, Book.Ink);
			y += l[i].Count * L + 7;
		}
	}
}

/// <summary>The thing itself, large, with its damage and kind beside it.</summary>
internal class ThingArt : Block
{
	private readonly int type;
	private readonly List<string> kind;
	private readonly float box;
	public override IEnumerable<int> Things => new[] { type };
	public ThingArt(int type, float w)
	{
		this.type = type;
		W = w;
		box = Math.Min(126, w * .62f);
		// the numbers stand in their own list, only the kind of the weapon is written here
		string word = Info.Kind(type);
		if (word != null && ContentSamples.ItemsByType[type].damage > 0 && word.IndexOf(',') is > 0 and var cut && word[(cut + 1)..].Trim() is { Length: > 1 } rest)
			word = char.ToUpper(rest[0]) + rest[1..];
		kind = Fit(word, w, .94f);
		H = box + 10 + kind.Count * 22;
	}
	public override void Draw(float x, float y)
	{
		float cx = x + W / 2;
		Book.Blot(cx - box * .72f, y - 6, box * 1.44f, box + 16, type, .44f);
		Book.Shade(cx - box * .4f, y + box - 8, box * .8f, 11, Book.Ink * .5f, type);
		Book.Thing(type, cx - box / 2, y, box, box, max: 5);
		for (int i = 0; i < kind.Count; i++)
			Book.Text(kind[i], cx - Book.Width(kind[i], .94f) / 2, y + box + 10 + i * 22, .94f, Book.Accent);
	}
}

/// <summary>A thing with its name and what kind of thing it is.</summary>
internal class Row : Block
{
	private readonly int type, seed;
	private readonly List<string> name, kind;
	private const float High = 48;
	private readonly float Box;
	public override IEnumerable<int> Things => new[] { type };
	public Row(int type, int seed, float w)
	{
		this.type = type;
		this.seed = seed;
		W = w;
		Box = Book.Wide(type, High, w > 230 ? 1.75f : 1.35f);
		name = Fit(Lang.GetItemNameValue(type), w - Box - 10, .94f);
		string k = Info.Kind(type);
		kind = Fit(string.IsNullOrEmpty(k) ? null : k, w - Box - 10, .80f);
		H = Math.Max(High, name.Count * 21.5f + kind.Count * 18.4f) + 6;
		Tilt = Lean(seed, .018f);
	}
	public override void Draw(float x, float y)
	{
		bool on = Book.In(x + Box + 10, y, W - Box - 10, name.Count * 21.5f);
		Book.Blot(x - 4, y - 3, Box + 8, High + 8, seed, .24f);
		Book.Thing(type, x, y, Box, High);
		for (int i = 0; i < name.Count; i++)
		{
			Book.Text(name[i], x + Box + 10, y + i * 21.5f, .94f, on ? Book.Red : Book.Accent);
			Book.Under(x + Box + 10, y + (i + 1) * 21.5f - 2, Book.Width(name[i], .94f), on ? Book.Red : Book.Accent * .55f, on ? 1.8f : 1.1f, seed + i);
		}
		Text(kind, x + Box + 10, y + name.Count * 21.5f + 1, .80f, 18.4f, Book.Faded);
		if (on)
			Book.Lead(type);
	}
}

/// <summary>How to get it: words, the bosses that come first and the pickaxe that is strong enough.</summary>
internal class Trail : Block
{
	private readonly Origin o;
	private readonly List<string> text, pick;
	private readonly List<int> boss = new();
	private readonly int seed;
	private const float S = .94f, L = 21.6f;
	public Trail(Origin o, int seed, float w)
	{
		this.o = o;
		this.seed = seed;
		W = w;
		text = Fit(o.Text, w, S);
		pick = o.pick > 0 ? Fit(FargoGuide.T("PickPower", o.pick), w - 40, .86f) : new();
		foreach (string b in o.b ?? Array.Empty<string>())
			if (GuideData.Chapters.FindIndex(c => c.k == b) is >= 0 and var i)
				boss.Add(i);
		H = text.Count * L + (pick.Count > 0 ? Math.Max(36, pick.Count * 20 + 4) : 0) + boss.Count * 42 + 4;
		Tilt = Lean(seed, .012f);
	}
	public override IEnumerable<int> Things => boss.Select(i => -(GuideData.Chapters[i].b.FirstOrDefault(b => !b.Mini)?.Type ?? 0)).Where(n => n != 0);
	/// <summary>The bosses stand one under another at the end.</summary>
	public override Vector2? Seat(int id) => boss.FindIndex(i => -(GuideData.Chapters[i].b.FirstOrDefault(b => !b.Mini)?.Type ?? 0) == id) is >= 0 and var n ? new Vector2(20, H - 25 - (boss.Count - 1 - n) * 42) : null;
	public override void Draw(float x, float y)
	{
		Text(text, x, y, S, L, Book.Ink);
		y += text.Count * L + 2;
		if (pick.Count > 0)
		{
			Book.Pixels(Terraria.GameContent.TextureAssets.Item[Tool()].Value, null, x + 17, y + 16, 34, 32, 1.5f);
			Text(pick, x + 40, y + 4, .86f, 20, Book.Faded);
			y += Math.Max(36, pick.Count * 20 + 4);
		}
		foreach (int i in boss)
		{
			string n = GuideData.Chapters[i].Name;
			bool open = Progress.Unlocked(i), on = open && Book.In(x, y, W, 40);
			Book.Icon(i, x + 20, y + 19, 40);
			float s = Math.Min(.92f, .92f * (W - 50) / Math.Max(1, Book.Width(n, .92f)));
			Book.Text(n, x + 46, y + 9, s, on ? Book.Red : Book.Accent);
			Book.Under(x + 46, y + 29, Book.Width(n, s), on ? Book.Red : Book.Accent * .7f, on ? 2 : 1.2f, seed + i);
			if (on)
				Book.LeadTo(i, n);
			y += 42;
		}
	}
	/// <summary>An ordinary pickaxe of the needed power, only as a picture.</summary>
	private int Tool()
	{
		int t = o.pick <= 59 ? ItemID.GoldPickaxe : o.pick <= 70 ? ItemID.NightmarePickaxe : o.pick <= 100 ? ItemID.MoltenPickaxe : o.pick <= 110 ? ItemID.CobaltPickaxe : o.pick <= 150 ? ItemID.MythrilPickaxe : o.pick <= 200 ? ItemID.PickaxeAxe : ItemID.Picksaw;
		Main.instance.LoadItem(t);
		return t;
	}
}

internal static partial class Pages
{
	/// <summary>Things of the same kind and about the same strength.</summary>
	private static List<int> Alike(int type)
	{
		var me = ContentSamples.ItemsByType[type];
		// compared by their number already
		if (Ranks.Near(type).Count > 1)
			return new();
		static bool Known(int t) => GuideData.ByType.ContainsKey(t) || About.Of(t) != null;
		IEnumerable<Item> all = ContentSamples.ItemsByType.Values.Where(i => i.type != type && Known(i.type) && Math.Abs(i.rare - me.rare) <= 1);
		if (me.damage > 0 && me.ammo == 0 && !me.accessory)
			all = all.Where(i => i.damage > 0 && i.ammo == 0 && !i.accessory && i.DamageType == me.DamageType && i.pick > 0 == me.pick > 0 && i.axe > 0 == me.axe > 0).OrderBy(i => (i.useStyle == me.useStyle && i.useAmmo == me.useAmmo ? 0 : 60) + Math.Abs(i.damage - me.damage));
		else
			return new();
		return all.Take(6).Select(i => i.type).ToList();
	}

	/// <summary>What it is needed for: the best things with their names, the others side by side.</summary>
	private static void Uses(List<int> l, string head)
	{
		// weapons that differ only in colour hang together in the collection, one of them speaks for all
		var known = new HashSet<string>();
		var twins = l.Where(t => Info.Kind(t) is { Length: > 0 } k && !known.Add(k + Lang.GetItemNameValue(t).Split(' ')[^1])).ToList();
		if (twins.Count > 2)
			l = l.Except(twins).Concat(twins).ToList();
		else
			twins.Clear();
		// one or two things never stay alone in the collection
		var first = l.Take(Math.Min(l.Count - twins.Count, l.Count > 14 || l.Count is 11 or 12 ? 8 : 10)).ToList();
		int seed = note;
		note += first.Count;
		Head(head, w => new Grid(first.Select((t, i) => (Func<float, Block>)(q => new Row(t, seed + i, q))), w), first.Count > 3 ? new[] { 424f } : new[] { 206f, 230 });
		var rest = l.Skip(first.Count).ToList();
		if (rest.Count > 0)
		{
			// what goes on never stands before its beginning
			var before = (after, below);
			Below();
			Head("AndFor", true, w => new Cabinet(head + l[0] + "|" + l.Count, rest, w), rest.Count > 14 ? new[] { 424f } : rest.Count > 6 ? new[] { 270f, 330, 424 } : new[] { 206f, 262, 330 });
			(after, below) = before;
		}
	}

	/// <summary>Recipes without the ones that only turn a wall or a platform back into its material.</summary>
	private static List<Recipe> Real(int type) => real.TryGetValue((type, WorldGen.crimson), out var l) ? l : real[(type, WorldGen.crimson)] = GuideData.Recipes(type).Where(r => !r.requiredItem.Any(q => GuideData.Recipes(q.type).Any(z => z.requiredItem.Any(i => i.type == type)))).OrderBy(r => r.requiredItem.Any(q => Foreign(r, q.type)) ? 1 : 0).ToList();

	/// <summary>Encyclopedia page of a thing.</summary>
	public static List<Page> Card(int type)
	{
		GuideData.ByType.TryGetValue(type, out var e);
		string place = Spot(type);
		Start(Mood(type));
		rng = new Random(type * 31 + 7);
		facts = new();
		mobs = new();
		left = new();
		// drawings of the place suit a thing that is found there, a crafted one needs drawings of its own kind
		// without a place or a boss of its own the page gets drawings of the kind of thing it is about
		var plainItem = ContentSamples.ItemsByType[type];
		// food is found in the strangest places, a penguin on the page of bacon would only confuse
		bool meal = Kinds.Of(type) == "food";
		theme0 = (meal ? Art.Topic("food").ToList() : place != null && place == Wild.Called("Sky") ? Art.Topic("sky").ToList() : Mood(type) != "contents" ? theme0 : Kinds.Of(type) is { } own && Art.Topic(own).Any() ? Art.Topic(own).ToList() : Art.Of(plainItem.createWall > 0 || plainItem.createTile >= 0 ? Main.tileFrameImportant[Math.Max(0, plainItem.createTile)] ? "g_home" : "g_build" : plainItem.accessory ? "g_gear" : "g_farm").o.ToList()).OrderBy(_ => rng.Next()).ToList();
		about = new() { type };
		if ((place == null || meal) && Kinds.Of(type) is { } sort)
			scrawl = "k_" + sort;
		supply = 0;
		kinds = false;
		// a crate is caught, it is no furniture
		if (ItemID.Sets.IsFishingCrate[type])
			Subject("fishing");
		dense = true;
		New(0);
		var h = new Heading(Lang.GetItemNameValue(type), .66f, type % 1000);
		Put(h, R(0, 14), 2);
		sheet.Mark(0, 0, Page.Width, h.H + 6);
		bool right = rng.Next(2) == 0;
		var art = new ThingArt(type, 158);
		float ax = right ? Page.Width - art.W - 4 : 4;
		Put(art, ax, h.H + 12);
		sheet.Mark(ax - 4, h.H + 6, art.W + 8, art.H + 12);
		floor = h.H + 8;
		last = Vector2.Zero;
		// what it is comes first, in words
		var told = About.Of(type);
		var (what, tip) = News(type, told);
		if (what != null)
			Head("WhatIs", w => new TextBlock(what, .94f, Book.Ink, w), 206, 230, 262, 300, 424);
		// then the most important for the player: how to get it. Everything else waits for the next pages
		var from = Origin.Of(type);
		var drops = Sources.Drops(type);
		bool craft = Real(type).Count > 0 && (from is null or { k: "craft" } || drops.Count == 0 && Sources.Sellers(type).Count == 0 && place == null);
		if (craft)
			Made1(type);
		Whereabouts(type, e, place);
		if (!craft)
			Made1(type);
		if (new Values(type, 200).Count > 1)
			Head("Numbers", w => new Values(type, w), 196, 206, 220);
		if (Purpose.Of(type) != null)
		{
			int seed = note++;
			Head("ForWhom", w => new ForWhom(type, seed, w), 200, 220, 250, 300);
		}
		// lines of the game without the jokes in quotes; beside our own words only what is new
		string more = told?.a == null ? Telling(type, told) : string.Join(" ", tip.Select(Fargo.Dot));
		if (!Fargo.Spelled(type) && more is { Length: > 0 })
			Head("Effect", w => new TextBlock(more, .92f, Book.Ink, w), 200, 230, 270, 330, 430);
		else if (told == null && Painter(type) is { } by)
			Place(w => new TextBlock(by, .92f, Book.Ink, w), 200, 230, 270);
		ItemGear(type);
		ItemFargo(type);
		ItemUse(type);
		Draw(type, 2);
		if (Demos.Has(type))
			Head(ContentSamples.ItemsByType[type].damage > 0 ? "Shows" : "InUse", w => new Demo(type, w, 215, type % 97), 270, 300, 330);
		if (told?.n?.Where(q => !taken.Contains(q)).ToArray() is { Length: > 0 } notes)
		{
			int seed = note++;
			Head("Useful", w => new Remarks(notes.Select(Lesson.In), seed, w), 230, 262, 300, 424);
		}

		// nobody should wait for a chance like this without a farm
		if (Farms.Of(type) != null || drops.Count > 0 && drops.All(q => q.npc > 0 && !ContentSamples.NpcsByNetId[q.npc].boss) && drops.Max(q => Odds.Rate(q.d)) is > 0 and < Farms.Little)
		{
			int seed = note++;
			Head("FarmHere", w => new FarmLink(type, seed, w), 212, 240, 280, 330);
		}

		ItemShimmer(type);

		// ---- how it is made
		HowMade(type);
		// where the materials come from: a view of every place with the thing that is got there
		var need = new List<(int item, string place)>();
		var seenParts = new HashSet<int> { type };
		void Dig(int t, int depth)
		{
			foreach (var q in Real(t).Take(1).SelectMany(r => r.requiredItem))
				if (seenParts.Add(q.type))
				{
					if (usual.Contains(q.type))
						continue;
					if (Real(q.type).Count > 0 && Origin.Of(q.type) is not { k: not "craft" } && !Bought(q.type) && depth < 3)
						Dig(q.type, depth + 1);
					else if (Found(q.type) is { } p && Wild.View(p) != null && need.All(n => n.place != p))
						need.Add((q.type, p));
				}
		}
		if (Made(type))
			Dig(type, 0);
		if (need.Count > 0)
		{
			int seed = note;
			note += 4;
			var views = need.Take(4).ToList();
			Head("WhereParts", w => new Grid(views.Select((q, i) => (Func<float, Block>)(z => new Photo(q.place, 0, z, seed + i, q.item))), w), views.Count > 1 ? new[] { 424f } : new[] { 206f, 224 });
		}
		Contents(type);
		var use = GuideData.AllUses(type);
		if (use.Count > 0)
			Uses(use, "UsedIn");
		var alike = Alike(type);
		if (alike.Count > 1)
		{
			int seed = note;
			note += 8;
			Head("Alike", w => new Grid(alike.Select((t, i) => (Func<float, Block>)(q => new Row(t, seed + i, q))), w), new[] { alike.Count > 2 ? 424f : 206 });
		}
		// who is met there: only to fill a page that is open anyway, and only when one has to go there for the thing
		if (place != null && from is not { k: "craft" or "shop" } && Before(type).Count == 0 && (pages.Count % 2 == 1 || Spare(424) > 250) && Wild.Living(place) is { Count: > 3 } herd)
		{
			// a slime in the mask of a bunny comes only at Halloween, and the game calls it just a slime
			var some = herd.Where(n => n != NPCID.SlimeMasked && n != plainItem.makeNPC && drops.All(d => d.npc != n)).OrderBy(n => (Harmless(n) ? 4 : 0) + rng.Next(6)).Take(9).ToList();
			int seed = rng.Next(100);
			string who = "=" + FargoGuide.T("AlsoThere", place);
			// on a page of their own they are large
			if (pages.Count % 2 == 1)
				Facing(who, w => new Herd(some.Take(8).ToList(), w, 410, seed), new[] { 424f }, true);
			else
				Head(who, true, w => Few(some, w, seed), new[] { 424f });
		}
		// the same modifiers suit every accessory: they only fill a place that is free anyway and never open a page
		Func<float, Block> better = null;
		if (plainItem.accessory && !plainItem.vanity && plainItem.CanHavePrefixes())
		{
			int seed = note++;
			Block Choice(float w) => new Titled(new Heading(Title("GearModifiers"), .43f, seed + type % 1000, 320), new Lines(Forge.Choice(), null, seed, w), seed);
			better = !Tuck(Choice, new[] { 240f, 262, 280 }) ? Choice : null;
		}
		// a page would stay empty: the boss that has to be beaten first, or the one it is meant for, fits there
		int boss = from?.b is { Length: > 0 } b0 ? GuideData.Chapters.FindIndex(c => c.k == (WorldGen.crimson && b0.Contains("eater") && b0.Contains("brain") ? "brain" : b0[0])) : -1, stage = e is { s: >= 0 } ? e.Stage : -1;
		string why = boss >= 0 ? "BeatFirst" : "ForFight";
		if (boss < 0)
			boss = stage;
		if (pages.Count % 2 == 1 && boss >= 0 && Progress.Unlocked(boss) && GuideData.Chapters[boss] is { ev: 0 } fight && Art.Has("Boss/" + fight.k))
		{
			New(0);
			dense = false;
			last = Vector2.Zero;
			Head(why, w => new Lair(boss, w, 5, 310), 360);
		}
		else if (pages.Count % 2 == 1 && better != null)
		{
			New(0);
			dense = false;
			last = Vector2.Zero;
			Place(better, 240, 262, 280);
		}
		// everything the book says about it elsewhere, about what is made of it and what it is made of
		Round(new[] { type }.Concat(use.Take(12)).Concat(Real(type).Take(1).SelectMany(r => r.requiredItem).Select(q => q.type)).ToList(), More(type));
		// a page that was begun for something too large and then left without a word
		if (!pages.Any(p => p.Blocks.Any(q => q.b is Herd or Titled { Herds: true })))
			for (int i = pages.Count - 2; i > 0; i--)
				if (!pages[i].Blocks.Any(q => Says(q.b)))
					pages.RemoveAt(i);
		return End();
	}
}
