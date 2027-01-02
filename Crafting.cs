using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FargoGuide;

/// <summary>
/// One place for "what can I craft" and "what is new": everything that can be had by now, laid out on shelves.
/// The shelves stand in the drawer at the left, the first of them shows what the bags are enough for right now.
/// </summary>
internal static class Crafting
{
	/// <summary>A shelf is kept in Book.Class like a class of a boss chapter, so the way back finds it again.</summary>
	private const string Mark = "craft:";
	internal const string Relics = Mark + "ench", Charms = Mark + "acc", Suits = Mark + "armor", Tools = Mark + "tools", Brews = Mark + "brew";
	/// <summary>Not a shelf but the word above the shelves of all classes.</summary>
	internal const string Arms = Mark + "arms";

	private static (List<Chapter> l, int at) chapter;
	public static int Chapter
	{
		get
		{
			if (chapter.l != GuideData.Chapters || chapter.at < 0)
				chapter = (GuideData.Chapters, GuideData.Chapters.FindIndex(c => c.k == "g_craft"));
			return chapter.at;
		}
	}

	public static bool Is(string cls) => cls?.StartsWith(Mark) == true;
	private static string Of(string guild) => Mark + guild;
	/// <summary>The class whose weapons lie on this shelf, or null.</summary>
	public static string Class(string shelf) => Is(shelf) && Array.IndexOf(Book.Classes, shelf[Mark.Length..]) > 0 ? shelf[Mark.Length..] : null;

	/// <summary>All shelves in their order, null is the first page. Without the word above the weapons.</summary>
	public static List<string> Shelves => new List<string> { null, Relics, Charms }.Concat(Book.Classes.Skip(1).Select(Of)).Concat(new[] { Suits, Tools, Brews }).ToList();

	/// <summary>The shelf before or after this one, or nothing at either end.</summary>
	public static bool Beside(string shelf, int d, out string next)
	{
		var l = Shelves;
		int i = l.IndexOf(shelf) + d;
		next = i >= 0 && i < l.Count ? l[i] : null;
		return i >= 0 && i < l.Count;
	}

	/// <summary>Name on the tongue: weapons stand under their own word, so the class is enough.</summary>
	public static string Name(string shelf) => shelf == null ? FargoGuide.T("ShelfNow") : Class(shelf) is { } c ? Guilds.Title(c) : FargoGuide.T("Shelf_" + shelf[Mark.Length..]);
	/// <summary>The same where nothing stands above it.</summary>
	public static string Whole(string shelf) => Class(shelf) is { } c ? FargoGuide.T("ShelfArms", Guilds.Title(c).ToLower()) : shelf is Relics or Tools ? FargoGuide.T("ShelfWhole_" + shelf[Mark.Length..]) : Name(shelf);
	/// <summary>Name of the picture, see Pen.Original.</summary>
	public static string Sign(string shelf) => shelf == null ? "shelf_now" : Class(shelf) ?? "shelf_" + shelf[Mark.Length..];

	// ---------- what lies on the shelves ----------

	/// <param name="Ready">Everything for it is in the bags.</param>
	/// <param name="Near">More than half of the parts is there.</param>
	/// <param name="Fresh">Came with this stage.</param>
	/// <param name="Rest">Could have been had before, but nobody did.</param>
	/// <param name="Old">Weak by now.</param>
	/// <param name="Made">New on this stage and already there.</param>
	internal record Lot(List<int> Ready, List<int> Near, List<int> Fresh, List<int> Rest, List<int> Old, List<int> Made);

	private static string stocked;
	private static readonly Dictionary<string, List<int>> stock = new();
	private static readonly HashSet<int> past = new();
	/// <summary>Of every part: how many of it the longest recipe takes. More than that in the bags changes nothing.</summary>
	private static readonly Dictionary<int, int> need = new();
	private static int from;
	/// <summary>The stage the player is on: everything is measured by the boss that comes next.</summary>
	public static Chapter Stage { get; private set; }
	public static void Forget() => stocked = null;

	/// <summary>Does it stand anywhere in the workshop.</summary>
	public static bool Holds(Item i) => Shelf(i) != null || GuideData.ByType.TryGetValue(i.type, out var e) && Smithy.Relic(e) && i.accessory;

	private static string Shelf(Item i)
	{
		if (GuideData.ByType.TryGetValue(i.type, out var e) && Smithy.Relic(e))
			return null;
		// a music box is an accessory as well, but nobody fights with it
		if (i.accessory && !i.vanity && i.wingSlot <= 0 && i.createTile < 0 && i.type != ItemID.MusicBox)
			return Charms;
		if (Armory.Class(i.type) is { } cls)
			return Of(cls);
		if (!i.vanity && !i.accessory && i.defense > 0 && (i.headSlot >= 0 || i.bodySlot >= 0 || i.legSlot >= 0))
			return Suits;
		if (i.wingSlot > 0 || i.pick > 0 || i.hammer > 0 && i.damage > 0 || i.shoot > 0 && Main.projHook[i.shoot] || i.mountType >= 0 && !MountID.Sets.Cart[i.mountType] || i.buffType > 0 && Main.lightPet[i.buffType])
			return Tools;
		return i.consumable && (i.healLife > 0 || i.healMana > 0 || i.buffType > 0 && !Main.debuff[i.buffType]) ? Brews : null;
	}

	/// <summary>Once for every stage: what can be had at all, and what of it is weak by now.</summary>
	private static void Stock()
	{
		string key = Book.CurrentChapter() + "|" + GuideData.Chapters.Count(Progress.Done) + "|" + Main.worldID + "|" + Main.GameMode + "|" + Progress.Mode + "|" + Progress.Eternity + "|" + Terraria.Localization.Language.ActiveCulture.Name;
		if (stocked == key)
			return;
		stocked = key;
		stock.Clear();
		past.Clear();
		need.Clear();
		Pages.Recount();
		var at = Stage = GuideData.Chapters[Book.CurrentChapter()];
		int x = Armory.Step(at.k);
		from = at.k is "start" ? 0 : at.k == "hm" ? Armory.Step("wof") : GuideData.Chapters.Take(GuideData.Bosses).Select(q => Armory.Step(q.k)).Where(q => q < x).DefaultIfEmpty(0).Max();
		var all = ContentSamples.ItemsByType.Values.Where(i => i.type > 0 && !i.questItem && !(Armory.Ours(i.type) && Armory.Guessed(i.type))).Select(i => (i, s: Shelf(i))).Where(q => q.s != null && Pages.Ready(at, q.i.type) && Lang.GetItemNameValue(q.i.type).Length > 0 && Gate.Possible(at, at, q.i.type)).ToList();
		foreach (var g in all.GroupBy(q => q.s))
			stock[g.Key] = g.Select(q => q.i.type).ToList();
		// what the book advises for this very fight is never called weak
		var advised = Pages.Advised(at);
		var (parts, pick) = (Pages.Outgrown(at), all.Where(q => Armory.Ours(q.i.type)).Select(q => q.i.pick).DefaultIfEmpty(0).Max());
		foreach (var (i, s) in all)
			if (!advised.Contains(i.type) && (parts.Contains(i.type) || i.pick > 0 && i.pick < pick || s != Brews && Armory.Level(i.type) + (Class(s) != null || s == Suits ? 2 : 5) < x))
				past.Add(i.type);
		foreach (int t in all.Select(q => q.i.type).Concat(Smithy.Types))
			foreach (var r in GuideData.Recipes(t))
				foreach (var q in r.requiredItem)
					foreach (int v in GuideData.Variants(r, q.type))
						need[v] = Math.Max(need.GetValueOrDefault(v), q.stack);
	}

	/// <summary>Everything of a shelf. Damage that belongs to no class is good for everybody.</summary>
	private static IEnumerable<int> On(string shelf) => stock.GetValueOrDefault(shelf, new()).Concat(Class(shelf) is { } c && !Guilds.Is(c) ? stock.GetValueOrDefault(Of("any"), new()) : new());

	/// <summary>The recipe that is nearest to its end, and how near it is. Recipes that change a banner into a thing count only for those who have the banner: it is given for fifty of its creatures.</summary>
	public static (Recipe r, float have) Best(int type)
	{
		(Recipe r, float have) best = (null, 0);
		foreach (var r in GuideData.Recipes(type))
			if (r.requiredItem.Count > 0 && !r.requiredItem.Any(q => q.createTile == TileID.Banners && Smithy.Count(r, q) == 0) && r.requiredItem.Average(q => Math.Min(1f, Smithy.Count(r, q) / (float)Math.Max(1, q.stack))) is var s && (best.r == null || s > best.have))
				best = (r, s);
		return best;
	}

	public static Lot Look(string shelf)
	{
		Stock();
		var lot = new Lot(new(), new(), new(), new(), new(), new());
		var near = new List<(int t, float have)>();
		bool Waits(int t) => Gate.Of(Stage, t).Count > 0;
		foreach (int t in On(shelf).Distinct())
		{
			var got = Collected.State(t);
			// potions are drunk and brewed again, a sword is made once
			bool can = got == Got.Craftable || shelf == Brews && got != Got.No && Book.CanCraft(t), old = past.Contains(t), fresh = Armory.Level(t) >= from;
			if (can && !old)
				lot.Ready.Add(t);
			else if (got is Got.Now or Got.Before && !can)
			{
				if (fresh)
					lot.Made.Add(t);
			}
			else if (old)
				lot.Old.Add(t);
			else if (Best(t) is { r: not null, have: >= .5f } b && !Waits(t))
				near.Add((t, b.have));
			else if (shelf == Suits && ContentSamples.ItemsByType[t].headSlot < 0)
				// the helmet speaks for the whole suit as long as nothing of it can be made
				continue;
			else if (fresh)
				lot.Fresh.Add(t);
			else if (Armory.Ours(t) && (GuideData.Recipes(t).Count > 0 || ContentSamples.ItemsByType[t].accessory))
				lot.Rest.Add(t);
		}
		IEnumerable<int> Sorted(IEnumerable<int> l) => l.OrderBy(t => (Waits(t) ? 2 : 0) + (!Armory.Ours(t) ? 2 : t >= ItemID.Count == (shelf == Brews) ? 1 : 0)).ThenByDescending(Armory.Level).ThenByDescending(t => ContentSamples.ItemsByType[t].rare).ThenByDescending(t => Class(shelf) != null ? Armory.Power(t) : 0).ThenBy(t => t);
		// the nearest ten are worth a word of their own, the others stay where they would stand without any parts
		near = near.OrderByDescending(q => q.have).ThenByDescending(q => Armory.Level(q.t)).ThenBy(q => q.t).ToList();
		foreach (var (t, _) in near.Skip(10))
			(Armory.Level(t) >= from ? lot.Fresh : lot.Rest).Add(t);
		lot.Near.AddRange(near.Take(10).Select(q => q.t));
		return new Lot(Sorted(lot.Ready).ToList(), lot.Near, Sorted(lot.Fresh).ToList(), Sorted(lot.Rest).ToList(), lot.Old.OrderBy(t => Collected.State(t) == Got.Craftable ? 0 : 1).ThenByDescending(Armory.Level).ThenBy(t => t).ToList(), lot.Made);
	}

	/// <summary>Changes when something that matters here was made, found or spent: then the pages have to be written anew.</summary>
	public static int Stamp()
	{
		Stock();
		int h = stocked.GetHashCode();
		foreach (var (t, n) in Book.Bags())
			if (need.TryGetValue(t, out int most))
				h += HashCode.Combine(t, Math.Min(n, most));
		return h;
	}
}

/// <summary>A thing on a shelf: what it does, and below it the parts with what is there already. What nobody makes tells where it is found.</summary>
internal class Ware : Block
{
	private const float Box = 36, NS = .86f, TS = .76f, FS = .72f, Cell = 26, Step = 33;
	private readonly int type, per;
	private readonly bool old, ready, counts;
	private readonly List<string> name, tell, wait, place;
	private readonly List<(int type, int need, int[] any)> parts = new();
	private readonly string first;
	private readonly float row;
	public Ware(int type, bool old, float w)
	{
		(this.type, this.old, W) = (type, old, w);
		float tw = w - Box - 9;
		name = Fit(Lang.GetItemNameValue(type), tw, NS);
		tell = Fit(Brief(type), tw, TS);
		first = Gate.Word(type);
		wait = first == null ? new() : Fit(first, tw, TS);
		ready = Book.CanCraft(type);
		place = new();
		// what usually falls from somebody or lies in a chest shows its recipe only to those who have half of it
		if (!old && Crafting.Best(type) is { r: { } r } best && (best.have >= .5f || Made(type)))
		{
			parts.AddRange(r.requiredItem.Select(q => (q.type, q.stack, GuideData.Variants(r, q.type).ToArray())));
			if (r.requiredTile.FirstOrDefault(-1) is >= 0 and var tile)
				place = Fit(FargoGuide.T("CraftAt", Stations.Name(tile)), tw, FS);
		}
		else if (!old)
			place = Fit(Where(type), tw, FS);
		per = Math.Max(1, (int)((tw + Step - Cell) / Step));
		counts = parts.Any(p => p.need > 1);
		row = Cell + (counts ? 15 : 4);
		H = Math.Max(Box, name.Count * NS * 21.5f + (tell.Count + wait.Count) * TS * 21.5f + (parts.Count + per - 1) / per * row + place.Count * FS * 21.5f) + 4;
	}

	/// <summary>A whole story has its own page, here its first sentence is enough.</summary>
	/// <param name="hard">A list of effects may also end at a comma, a list of places may not.</param>
	private static string Cut(string say, bool hard = true)
	{
		if (say == null || say.Length <= 92)
			return say;
		int cut = new[] { say.IndexOf(". ", 18), say.IndexOf("; ", 18) }.Where(q => q > 0).DefaultIfEmpty(-1).Min();
		return cut > 0 && (cut < 100 || !hard) ? say[..cut] : hard && say.LastIndexOf(", ", 92) is > 24 and var at ? say[..at] : say;
	}

	/// <summary>It is made and not found: nobody drops or sells it, and it lies in no chest.</summary>
	private static bool Made(int t) => GuideData.Recipes(t).Count > 0 && (!Armory.Ours(t) || GuideData.Craft.Contains(t) || GuideData.ByType.TryGetValue(t, out var e) && e.cr == 1 || Sources.Drops(t).Count == 0 && Sources.Shop(t) == 0 && Sources.Boxes(t).Count == 0 && Origin.Found(t) == null && GuideData.Source(t) == null);

	private static string Where(int t)
	{
		if (Pages.Usually(t) && !Made(t) || Crafting.Best(t).r == null && Armory.Ours(t) && GuideData.Source(t) == null)
		{
			// the book would name the parts, but who drops it says more
			if (Sources.Drops(t).FirstOrDefault() is { npc: > 0 } d)
				return FargoGuide.T("AutoDrop", Lang.GetNPCNameValue(d.npc));
			if (Sources.Shop(t) is > 0 and var who)
				return FargoGuide.T("AutoSell", Lang.GetNPCNameValue(who));
			if (Sources.Boxes(t).FirstOrDefault() is { box: > 0 } b)
				return FargoGuide.T("AutoBox", Lang.GetItemNameValue(b.box));
		}
		return Cut(Pages.From(t), false);
	}

	private static string Brief(int type)
	{
		var i = ContentSamples.ItemsByType[type];
		// of a tool its power matters and not how hard it hits
		string kind = i.pick + i.hammer + i.axe <= 0 || i.accessory ? Info.Kind(type) : FargoGuide.T("ToolPower", string.Join(", ", new[] { i.pick > 0 ? FargoGuide.T("ToolPick", i.pick) : null, i.hammer > 0 ? FargoGuide.T("ToolHammer", i.hammer) : null, i.axe > 0 ? FargoGuide.T("ToolAxe", i.axe * 5) : null }.Where(s => s != null))), say = Cut(Info.Effect(type));
		return kind.Length > 0 && say.Length > 0 ? kind + ". " + say : kind + say;
	}
	public override IEnumerable<int> Things => new[] { type };
	public override void Draw(float x, float y)
	{
		Book.Thing(type, x, y, Box, Box, max: 1.6f, first: first);
		var (a, b) = old ? (Book.Faded, Book.Faded * .85f) : (ready ? Book.Green : Book.Accent, Book.Ink);
		x += Box + 9;
		y -= 2;
		void Say(List<string> l, float s, Color c)
		{
			Text(l, x, y, s, s * 21.5f, c);
			y += l.Count * s * 21.5f;
		}
		Say(name, NS, a);
		Say(tell, TS, b);
		Say(wait, TS, Swap.Wait);
		for (int i = 0; i < parts.Count; i++)
		{
			var (t, need, any) = parts[i];
			float cx = x + i % per * Step, cy = y + 3 + i / per * row;
			int have = any.Sum(Book.Owned);
			Book.Thing(any.Length > 1 ? any.Prepend(t).Distinct().Take(6).ToArray() : new[] { t }, cx, cy, Cell, Cell, tick: false);
			if (need > 1)
			{
				string s = have >= need ? need.ToString() : have + "/" + need;
				float z = Math.Min(.68f, .68f * (Step - 2) / Book.Width(s, .68f));
				// a soul throws its sparks over the line below it
				Book.Over(() => Book.Text(s, cx + Cell / 2 - Book.Width(s, z) / 2, cy + Cell - 2, z, have >= need ? Book.Green : Book.Faded));
			}
			else if (have > 0 && !ready)
				Book.Over(() => Book.Medal("Done", cx + Cell - 4, cy + 4, Color.White));
		}
		y += (parts.Count + per - 1) / per * row;
		Say(place, FS, Book.Faded);
	}
}

/// <summary>All shelves in a list: what can be made of each right now and how much is new. A click opens the shelf.</summary>
internal class ShelfLine : Block
{
	private readonly string shelf, name, now, fresh;
	private readonly float s;
	private const float NS = .96f, CS = .80f;
	public ShelfLine(string shelf, int ready, int news, float h)
	{
		(this.shelf, H) = (shelf, h);
		name = Crafting.Whole(shelf);
		now = ready > 0 ? FargoGuide.T("ShelfReady", ready) : null;
		fresh = news > 0 ? FargoGuide.T("ShelfFresh", news) : null;
		s = Math.Min(NS, NS * (Page.Width - 56 - Side) / Book.Width(name, NS));
	}
	private float Side => (now == null ? 0 : Book.Width(now, CS) + 12) + (fresh == null ? 0 : Book.Width(fresh, CS) + 12);
	public override void Draw(float x, float y)
	{
		bool on = Book.In(x, y, Page.Width, H);
		if (on)
			Book.Img(Book.Tex("Pixel"), x - 4, y, Page.Width + 8, H, new Color(220, 90, 140) * .20f);
		Book.Symbol(Crafting.Sign(shelf), x + 20, y + H / 2, 27);
		float mid = y + H / 2 - 1, at = x + Page.Width - 4;
		Book.Text(name, x + 46, mid - 10.4f * s, s, on ? Book.Red : Book.Ink);
		if (fresh != null)
			Book.Text(fresh, at -= Book.Width(fresh, CS), mid - 10.4f * CS, CS, Book.Faded);
		if (now != null)
			Book.Text(now, at - (fresh == null ? 0 : 12) - Book.Width(now, CS), mid - 10.4f * CS, CS, Book.Green);
		for (float q = x + 54 + Book.Width(name, s), end = x + Page.Width - 4 - Side; q < end; q += 9)
			Book.Img(Book.Tex("Pixel"), q, y + H / 2 + 7, 3, 2, Book.Faded * .45f);
		if (!on || !Book.Clicked())
			return;
		SoundEngine.PlaySound(SoundID.MenuTick);
		Book.OpenShelf(shelf);
	}
}

internal static partial class Pages
{
	private static List<Page> Shop(Chapter c)
	{
		Collected.Reset();
		if (Book.Class == Crafting.Relics)
			return Crafts(c);
		// every list counts the stage of the player first, only then it is known which chapter stands behind the questions
		var lots = Book.Class == null ? Crafting.Shelves.Skip(1).Where(s => s != Crafting.Relics).ToDictionary(s => s, Crafting.Look) : new() { [Book.Class] = Crafting.Look(Book.Class) };
		Gate.Page = Crafting.Stage;
		New(0);
		var h = new Heading(Book.Class == null ? c.Name : Crafting.Whole(Book.Class), .62f, 9);
		Put(h, 8, 2);
		sheet.Mark(0, 0, Page.Width, h.H + 4);
		floor = h.H + 6;
		last = Vector2.Zero;
		void Say(string text, Color tone)
		{
			var b = new TextBlock(text, .88f, tone, 424);
			Put(b, 4, floor);
			sheet.Mark(0, floor, Page.Width, b.H + 2);
			floor += b.H + 2;
		}
		if (Book.Class == null)
			Tallies(lots, Say);
		else
		{
			var lot = lots[Book.Class];
			Say(FargoGuide.T(Gate.Page.k is "start" or "hm" ? "ShelfStage" : "ShelfBoss", Gate.Page.Name), Book.Ink);
			if (lot.Ready.Count + lot.Near.Count + lot.Fresh.Count + lot.Rest.Count + lot.Old.Count + lot.Made.Count == 0)
				Say(FargoGuide.T("ShelfEmpty"), Book.Faded);
			Goods(lot.Ready, "CraftReady");
			Goods(lot.Near, "CraftNear");
			Goods(lot.Fresh, "CraftFresh");
			Goods(lot.Rest, "CraftRest");
			Goods(lot.Old, "NewOld", true);
			if (lot.Made.Count > 0)
				Heap(lot.Made.Select(t => (new[] { t }, (string)null)).ToList(), 40, "CraftMade");
		}
		return End();
	}

	/// <summary>The first page: all shelves with their numbers, then what the bags are enough for, and what the next boss will open.</summary>
	private static void Tallies(Dictionary<string, Crafting.Lot> lots, Action<string, Color> say)
	{
		var relics = Smithy.Now().Where(m => !Collected.Had(m.Type)).ToList();
		var made = relics.Where(m => m.Ready).Select(m => m.Type).ToList();
		int all = made.Count + lots.Values.SelectMany(l => l.Ready).Distinct().Count(), step = relics.Select(m => m.E.Stage).DefaultIfEmpty(0).Max();
		say(FargoGuide.T(all > 0 ? "ShelfCount" : "ShelfNone", all), all > 0 ? Book.Green : Book.Faded);
		var shelves = Crafting.Shelves.Skip(1).ToList();
		float high = Math.Min(35, (Page.Height - 6 - floor) / shelves.Count);
		foreach (string s in shelves)
		{
			Put(s == Crafting.Relics ? new ShelfLine(s, made.Count, relics.Count(m => !m.Ready && m.E.Stage == step), high) : new ShelfLine(s, lots[s].Ready.Count, lots[s].Near.Count + lots[s].Fresh.Count, high), 0, floor);
			floor += high;
		}
		sheet.Mark(0, 0, Page.Width, Page.Height);
		New(0);
		(floor, last) = (0, Vector2.Zero);
		const int most = 6;
		var told = new HashSet<int>();
		foreach (string s in shelves)
		{
			var l = (s == Crafting.Relics ? made : lots[s].Ready).Where(t => told.Add(t)).ToList();
			if (l.Count == 0)
				continue;
			Goods(l.Take(most).ToList(), "=" + Crafting.Whole(s));
			if (l.Count <= most)
				continue;
			if (floor + 34 > Page.Height - 10)
			{
				New(0);
				(floor, last) = (0, Vector2.Zero);
			}
			Put(new Command(FargoGuide.T("ShelfMore", l.Count - most), () => Book.OpenShelf(s), 300), 8, floor - 4);
			sheet.Mark(0, floor - 4, Page.Width, 34);
			floor += 34;
		}
		// what lacks only a little, of everything the nearest first
		var near = relics.Where(m => !m.Ready && m.Have >= .5f).Select(m => (t: m.Type, have: m.Have)).Concat(lots.Values.SelectMany(l => l.Near).Distinct().Select(t => (t, have: Crafting.Best(t).have))).OrderByDescending(q => q.have).ThenByDescending(q => Armory.Level(q.t)).ThenBy(q => q.t).Select(q => q.t).Take(8).ToList();
		Goods(near, "CraftNear");
		if (Smithy.Later() is { stage: > 0 } next)
			Head("CraftLater", w => new CraftLater(next.stage, next.l, 3, w), 424);
	}

	/// <summary>A plain list in two columns. The whole rest of the paper belongs to it, and it goes on over as many pages as it needs.</summary>
	private static void Goods(List<int> l, string head, bool old = false)
	{
		const float w = 205;
		for (int i = 0; i < l.Count;)
		{
			float room = Page.Height - 4 - floor - (i == 0 ? 36 : 0);
			if (room < (i == 0 ? 120 : 70))
			{
				New(0);
				(floor, last) = (0, Vector2.Zero);
				continue;
			}
			int n = 0;
			float left = 0, right = 0;
			var made = new List<Block>();
			for (; i + n < l.Count; n++)
			{
				var b = new Ware(l[i + n], old, w);
				ref float side = ref (left <= right ? ref left : ref right);
				if (side + b.H > room)
					break;
				side += b.H + 7;
				made.Add(b);
			}
			if (n == 0 && floor > 0)
			{
				New(0);
				(floor, last) = (0, Vector2.Zero);
				continue;
			}
			// higher than the paper: the list has to go on all the same
			if (n == 0)
			{
				made.Add(new Ware(l[i], old, w));
				n = 1;
			}
			Block grid = new Grid(made.Select(q => (Func<float, Block>)(_ => q)), 424);
			int seed = i + head.Length;
			Block b2 = i == 0 ? new Titled(new Heading(Title(head), .42f, seed, 424), grid, seed) : grid;
			Put(b2, 4, floor);
			sheet.Mark(0, floor, Page.Width, b2.H + 6);
			floor += b2.H + 12;
			i += n;
		}
	}

	/// <summary>Everything that the book advises for this fight: accessories, armor and weapons of all classes.</summary>
	internal static HashSet<int> Advised(Chapter at) => (at.acc?.Values.SelectMany(q => q.Values).SelectMany(g => g).SelectMany(g => g) ?? Array.Empty<string>()).Concat(at.rec?.Values.SelectMany(g => g).SelectMany(g => g) ?? Array.Empty<string>())
		.Concat(at.arm?.Values.SelectMany(l => l).Where(q => GuideData.Sets.ContainsKey(q[0])).SelectMany(q => GuideData.Sets[q[0]].p) ?? Array.Empty<string>())
		.Concat(at.wep?.Values.SelectMany(a => a.one.Concat(a.many).Concat(a.more ?? new())) ?? Array.Empty<string>()).Select(GuideData.Item).Where(t => t > 0).ToHashSet();

	/// <summary>Accessories that are only a part of something better that can be had by now. What the book advises for this very fight is never among them.</summary>
	internal static HashSet<int> Outgrown(Chapter at)
	{
		var advised = Advised(at);
		return styles.SelectMany(s => Known("all", s.k)).Where(t => Ready(at, t)).SelectMany(t => Inside(t)).Where(t => !advised.Contains(t)).ToHashSet();
	}
}
