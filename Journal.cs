using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>Arrow between two things that already stand on the page.</summary>
internal class Link : Block
{
	private readonly Vector2 a, b;
	private readonly int seed;
	public Link(Vector2 a, Vector2 b, int seed) { this.a = a; this.b = b; this.seed = seed; H = 0; }
	public override void Draw(float x, float y) => Book.Arrow(x + a.X, y + a.Y, x + b.X, y + b.Y, seed % 2 == 0 ? .22f : -.22f, Book.Accent, 2, seed);
}

/// <summary>
/// Pages of the journal. Nothing has a fixed place: drawings are put down first, notes are squeezed into the space that is left,
/// each with its own width and slant. The same chapter always looks the same, because all chance comes from its name.
/// </summary>
internal static partial class Pages
{
	private static List<Page> pages;
	private static Sheet sheet;
	private static Random rng;
	private static string theme;
	private static float floor;
	private static int note;

	// ---------- paper ----------
	private static void Start(string k)
	{
		bare = null;
		waysTold.Clear();
		// nothing of the page that was made before may be left over, or the same chapter would look different the next time
		(last, floor, target) = (Vector2.Zero, 0, null);
		Anywhere();
		pages = new();
		theme = k;
		note = 0;
		rng = new Random(k.Aggregate(17, (h, c) => unchecked(h * 31 + c)));
		// studies of the boss itself first, then drawings of things that belong here, each of them once
		static IEnumerable<string> Pen(string c, int n) => Enumerable.Range(0, n).Select(i => "Pen/" + c + i).Where(Art.Has);
		left = Pen(k + "p", 6).ToList();
		seen = new();
		theme0 = Art.Of(k).o.OrderBy(_ => rng.Next()).ToList();
		// who is described in the chapter is not photographed once more
		var foes = GuideData.Chapters.Find(c => c.k == k)?.foes;
		mobs = Art.Of(k).m.Select(m => m.n).Where(n => Progress.ChapterOf(n) == null && foes?.Any(f => f.npc == n) != true).ToList();
		facts = GuideData.Chapters.Find(c => c.k == k)?.facts?.Where(q => q.Suits(Book.Class)).ToList() ?? new();
		spoils = 999;
		when.Clear();
		fill = true;
		about = new();
		scrawl = k;
		kinds = true;
		dense = false;
		target = null;
		supply = left.Count + theme0.Count(Art.Has);
	}

	/// <summary>How many drawings are still waiting for a place.</summary>
	private static int supply;
	/// <summary>What the whole article is about: drawings of it suit any of its pages.</summary>
	private static HashSet<int> about = new();
	/// <summary>Which small marks suit the page.</summary>
	private static string scrawl;
	/// <summary>May things of the same kind be drawn here: other swords beside a sword only confuse on its own page.</summary>
	private static bool kinds = true;

	/// <param name="drawings">0: the whole page belongs to one large thing, no place is kept for drawings.</param>
	private static void New(int drawings = -1)
	{
		pages.Add(new Page());
		sheet = pages[^1].Sheet;
		floor = 0;
		// a different pale view on every page, larger or smaller, nearer to one corner or another
		bool leftPage = pages.Count % 2 == 1;
		float z = rng.Next(3) == 0 ? R(.94f, 1.03f) : R(.66f, .92f), vw = (Page.Width + 24) * z, vh = (Page.Height + 10) * z;
		float vx = R(-12, Page.Width + 12 - vw), vy = R(-14, Math.Max(-13, Page.Height - 4 - vh));
		Put(new Backdrop($"Back/{View(theme)}{pages.Count % 4}", rng.Next(2) == 0, R(.70f, .95f), z), vx, vy);
		// here and there a stroke along the outer edge of the paper or above the writing, never through the name of the page
		if (rng.Next(10) < 3)
		{
			bool above = rng.Next(3) == 0;
			Put(new Edge(rng.Next(3), above, R(70, 190), rng.Next(100)), above ? R(20, 220) : leftPage ? -14 : Page.Width + 5, above ? -10 : R(30, 260));
		}
		if (drawings == 0 || !fill || supply <= 0)
			return;
		supply -= 2;
		// a place for a drawing is kept before anything is written, and never the same one
		float kw = R(136, 216), kh = R(124, 226), at = rng.Next(20) is var v && v < 6 ? R(0, 110) : v < 15 ? R(110, 250) : R(250, 400);
		bool outside = rng.Next(20) < 13;
		sheet.Keep(outside == leftPage ? 0 : Page.Width - kw, Math.Min(at, Page.Height - kh - 2), kw, kh);
	}

	/// <summary>Whose pale views stand behind the writing. Souls have four sets of their own.</summary>
	private static string View(string k) => k.StartsWith("s_") ? "soul" + k.Aggregate(0, (h, c) => h + c) % 4 : k switch { "g_shop" => "contents", "g_craft" => "g_gear", "g_money" => "ev_pirate", "g_fight" => "g_arena", _ => k };

	private static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

	private static List<Page> End()
	{
		if (pages.Count % 2 == 1)
			New();
		// a spread without a word is not worth turning to
		while (pages.Count > 2 && !pages[^1].Blocks.Concat(pages[^2].Blocks).Any(q => Says(q.b)))
			pages.RemoveRange(pages.Count - 2, 2);
		Fill();
		return pages;
	}

	private static void Put(Block b, float x, float y) => (target ?? pages[^1]).Blocks.Add((b, x, y));

	/// <summary>Articles are packed closely: every note has its own title, so it may stand in a free place of an earlier page.</summary>
	private static bool dense;
	private static Page target;
	private static bool Tuck(Func<float, Block> make, float[] widths)
	{
		if (!dense)
			return false;
		foreach (var p in pages.Skip(after))
		{
			(target, sheet, floor) = (p, p.Sheet, p == pages[after] ? below : 0);
			if (Try(make, widths))
			{
				(target, sheet) = (null, pages[^1].Sheet);
				return true;
			}
		}
		(target, sheet) = (null, pages[^1].Sheet);
		return false;
	}

	/// <summary>Notes end a little above the line with the way back: a name or a photo must not sit on it.</summary>
	private const float Foot = Page.Height - 10;

	/// <summary>Looks for a free place for a block of any of the widths. The place that is found first is not always taken.</summary>
	private static (float x, float y, Block b)? Find(Func<float, Block> make, float[] widths)
	{
		(float, float, Block)? best = null;
		float cost = 1e9f;
		foreach (float w in widths.OrderBy(_ => rng.Next()))
		{
			var b = make(w);
			bool ltr = rng.Next(2) == 0;
			float bonus = R(0, 34) - w * .06f;
			for (float y = floor; y + b.H <= Math.Max(Foot, Math.Min(b.H, Page.Height)); y += 6)
			{
				if (y - floor + bonus >= cost)
					break;
				bool hit = false;
				for (float i = 0; i <= Page.Width - b.W && !hit; i += 8)
				{
					float x = ltr ? i : Page.Width - b.W - i;
					if (!sheet.Free(x, y, b.W, b.H))
						continue;
					hit = true;
					cost = y - floor + bonus;
					best = (x, y, b);
				}
				if (hit)
					break;
			}
		}
		return best;
	}

	private static Vector2 last;

	private static bool Try(Func<float, Block> make, float[] widths)
	{
		if (Find(make, widths) is not { } f)
			return false;
		var (x, y, b) = f;
		// a hand never starts exactly at the edge
		for (int t = 0; t < 6; t++)
		{
			float dx = R(-12, 12), dy = R(0, 9);
			if (y + dy + b.H > Foot || !sheet.Free(x + dx, y + dy, b.W, b.H))
				continue;
			x += dx;
			y += dy;
			break;
		}
		Put(b, x, y);
		b.Occupy(sheet, x, y);
		last = new Vector2(x, y);
		where = pages.IndexOf(target ?? pages[^1]);
		return true;
	}

	/// <summary>A note is tried on many pages: it is written only once for every width.</summary>
	private static Func<float, Block> Once(Func<float, Block> make)
	{
		var done = new Dictionary<float, Block>();
		return w => done.TryGetValue(w, out var b) ? b : done[w] = make(w);
	}

	private static void Place(Func<float, Block> make, params float[] widths)
	{
		make = Once(make);
		if (pages.Count == 0)
			New();
		if (Tuck(make, widths) || Try(make, widths))
			return;
		New();
		if (Try(make, widths))
			return;
		// too big to stand next to a drawing
		pages.RemoveAt(pages.Count - 1);
		New(0);
		if (Try(make, widths))
			return;
		var b = make(widths.Max());
		Put(b, 0, 0);
		sheet.Mark(0, 0, Page.Width, Page.Height);
	}

	/// <summary>Heading that never stays alone at the end of a page.</summary>
	private static void Head(string key, Func<float, Block> first, params float[] widths) => Head(key, false, first, widths);

	private static string Title(string key) => key[0] == '=' ? key[1..] : FargoGuide.T(key);

	private static void Head(string key, bool small, Func<float, Block> first, float[] widths)
	{
		if (pages.Count == 0)
			New();
		int seed = rng.Next(1000);
		float size = small ? R(.35f, .385f) : rng.Next(3) == 0 ? R(.50f, .56f) : R(.41f, .47f);
		var Make = Once(w => new Titled(new Heading(Title(key), size, seed, Math.Clamp(w + 46, 236, 420)), first(w), seed));
		if (Tuck(Make, widths))
			return;
		// the next section does not climb above the previous one
		floor = Math.Max(floor, last.Y * .55f);
		for (int t = 0; t < 3; t++)
		{
			if (Try(Make, widths))
			{
				floor = last.Y + 14;
				return;
			}
			last = Vector2.Zero;
			// too big to stand next to a drawing: the page that was begun for it is still clean and is taken away again
			if (t == 1)
				pages.RemoveAt(pages.Count - 1);
			New(t == 0 ? -1 : 0);
		}
		Place(first, widths);
	}

	/// <summary>Plain handwriting that flows around the drawings.</summary>
	private static void Write(string text, float scale = .94f, Color? c = null, float maxW = 400, int side = 0)
	{
		if (string.IsNullOrWhiteSpace(text))
			return;
		for (int t = 0; t < 3; t++)
		{
			var f = new Flow(sheet, text, floor, scale, rng.Next(10000), 0, Page.Width, c, maxW, side);
			Put(f, 0, 0);
			floor = f.Bottom + 4;
			if (f.Done)
				return;
			text = f.Rest;
			side = 0;
			New();
		}
	}

	private static readonly float[] big = { 200, 208, 216, 238, 268, 310, 430 }, mid = { 168, 186, 204, 212, 236, 270 };

	private static void Notes(List<(Entry e, Drop d, bool ev)> l, string head = null, Vector2? from = null, bool small = false)
	{
		for (int i = 0; i < l.Count; i++)
		{
			var (e, d, ev) = l[i];
			int seed = note++;
			bool b = d == null && (e.c is "weapon" or "eternity" || e.c == "acc" && l.Count < 12);
			Block Make(float w) => new ItemNote(e.Type, w, seed, b, d, ev);
			int page = pages.Count;
			if (head != null)
				Head(head, small, Make, b ? big : mid);
			else
				Place(Make, b ? big : mid);
			head = null;
			if (from is { } f && pages.Count == page && i < 4 && pages[^1].Blocks[^1].b is ItemNote n)
			{
				var to = last + n.Center;
				if (Vector2.Distance(f, to) is > 60 and < 165)
					Put(new Link(f + Vector2.Normalize(to - f) * 62, to - Vector2.Normalize(to - f) * 36, seed), 0, 0);
			}
		}
	}

	private static void Heap(List<(int[], string)> cells, float size = 46, string head = null)
	{
		while (cells.Count > 0)
		{
			// one collection with its title: loose parts of it would only raise the question what they are
			int n = Math.Min(cells.Count, cells.Count is > 24 and < 30 ? 15 : 24);
			var part = cells.Take(n).ToList();
			var widths = n > 12 ? new[] { 330f, 380, 434 } : n > 5 ? new[] { 222f, 276, 330, 384 } : new[] { 168f, 222, 280, 334 };
			if (head != null)
				Head(head, true, w => new Scatter(part, size, w), widths);
			else
				Place(w => new Scatter(part, size, w), widths);
			head = null;
			cells = cells.Skip(n).ToList();
		}
	}

	// ---------- text ----------
	internal static string Pct(float r)
	{
		float p = r * 100;
		// "0%" would say that it never drops
		if (p is > 0 and < .05f)
			return FargoGuide.T("FixOneIn", Tally.Num((int)MathF.Round(1 / r)));
		string s = p >= 10 && Math.Abs(p - MathF.Round(p)) < .05f || p >= 99.9f ? p.ToString("0") : p.ToString(p < .05f ? "0.###" : p < 1 ? "0.##" : "0.#", System.Globalization.CultureInfo.InvariantCulture);
		return (FargoGuide.Russian ? s.Replace('.', ',') : s) + "%";
	}

	private static string Names(Boss b) => b.it.Select((id, i) => (id, i)).Aggregate(FargoGuide.Russian ? b.ru : b.en, (t, q) => t.Replace("{" + q.i + "}", "«" + Lang.GetItemNameValue(GuideData.Item(q.id)) + "»"));

	/// <summary>How to summon: the thing in a ring, an arrow and the sentence.</summary>
	private class SummonLine : Block
	{
		private readonly List<int> it;
		private readonly List<string> text;
		private readonly float dx;
		private const float S = .96f, L = 22.6f;
		public SummonLine(List<int> it, string s, float w)
		{
			this.it = it;
			dx = it.Count > 0 ? it.Count * 58 + 40 : 0;
			// a long word needs room beside the pictures
			W = Math.Min(Page.Width, Math.Max(w, dx + 142));
			text = Fit(s, W - dx, S);
			H = Math.Max(it.Count > 0 ? 78 : 0, text.Count * L + 8);
			Tilt = Lean(s.Length, .022f);
		}
		public override void Draw(float x, float y)
		{
			float cy = y + Math.Min(H, 140) / 2 - 34;
			if (it.Count > 0)
				Book.Blot(x - 6, cy - 6, it.Count * 58 + 10, 78, it[0], .36f);
			for (int i = 0; i < it.Count; i++)
				Book.Thing(it[i], x + i * 58, cy + (i % 2) * 6, 54, 62);
			if (it.Count > 0)
			{
				Book.Ring(x - 3, cy - 3, it.Count * 58 + 2, 72, Book.Accent, 1.9f, it.Count + 2, 1.3f);
				Book.Arrow(x + dx - 6, y + 12 + Math.Min(H, 140) * .1f, x + it.Count * 58 + 6, cy + 28, -.3f, Book.Accent, 2, 2);
			}
			for (int i = 0; i < text.Count; i++)
				Book.Text(text[i], x + dx + i * 5 % 7, y + Math.Max(0, (Math.Min(H, 140) - text.Count * L) / 2 - 3) + i * L, S, Book.Ink);
		}
	}

	private static Block SummonOf(Boss b, float w) => new SummonLine(b.it.Select(GuideData.Item).Where(t => t > 0).ToList(), Names(b), w);
	private static string Tip(Boss b) => b.tip != null && Language.GetTextValue("Mods.FargowiltasSouls.AdvisorEntries." + b.tip + ".DeviTip") is { } t && !t.StartsWith("Mods.") && t.Length > 3 ? Info.Dots(t) : null;

	private static readonly string[] order = { "weapon", "armor", "ench", "force", "soul", "eternity", "acc", "ammo", "energizer", "material", "summon", "misc" };

	/// <summary>Open chest in the middle of the notes, arrows go from it to the things.</summary>
	private static void Loot(Boss b, string head = null)
	{
		string How(Drop d) => Pct(d.Rate) + (d.Max > 1 ? d.Min == d.Max ? " ×" + d.Max : $" ×{d.Min}–{d.Max}" : "") + (d.Bag ? ", " + FargoGuide.T("FromBag") : "");
		var l = Progress.Loot(b.Type);
		bool Main(Drop d) => GuideData.ByType.TryGetValue(d.Type, out var e) && e.Fits(Book.Class) && e.c is not ("tile" or "vanity" or "pet");
		var main = l.Where(Main).ToList();
		var more = Progress.Loot(b.Type, true).Where(d => l.All(q => q.Type != d.Type)).ToList();
		var small = l.Where(d => !main.Contains(d) && (!GuideData.ByType.TryGetValue(d.Type, out var e) || e.Fits(Book.Class))).Concat(more.Where(d => !Main(d))).Select(d => (new[] { d.Type }, FargoGuide.T("Chance", How(d)))).ToList();
		var notes = main.Select(d => (GuideData.ByType[d.Type], d, false)).Concat(more.Where(Main).Select(d => (GuideData.ByType[d.Type], d, true))).ToList();
		Vector2? from = null;
		if (head != null)
		{
			Head(head, w => new Chest(w), 104, 118, 130);
			spoils = pages.Count - 1;
			from = last + new Vector2(pages[^1].Blocks[^1].b.W, pages[^1].Blocks[^1].b.H) / 2;
		}
		Notes(notes, null, from);
		if (small.Count > 0)
			Heap(small, 40);
	}

	private static void Items(List<Entry> l, string head = null)
	{
		// Mutant Mod is only a helper here, so its small things go to one heap
		var helper = l.Where(e => e.id.StartsWith("Fargowiltas/") && e.c is not ("weapon" or "energizer")).ToList();
		l = l.Except(helper).ToList();
		foreach (string c in order)
		{
			var q = l.Where(e => e.c == c).Select(e => (e, (Drop)null, false)).ToList();
			if (q.Count == 0)
				continue;
			// a lone thing does not need a title of its own
			bool own = head == null && q.Count > 1;
			Notes(q, own ? "Cat_" + c : head, null, own);
			head = null;
		}
		foreach (var (name, part) in new[] { ("Cat_helper", helper), ("Cat_rest", l.Where(e => !order.Contains(e.c)).ToList()) })
		{
			if (part.Count == 0)
				continue;
			Heap(part.Select(e => (new[] { e.Type }, (string)null)).ToList(), 46, name);
		}
	}

	private static List<int> Potions(Chapter c, string cls)
	{
		int At(string k) => GuideData.Chapters.Find(q => q.k == k).Index;
		int i = c.Index;
		int hm = At("hm"), ml = At("ml");
		var l = new List<int> { i >= ml ? ItemID.SuperHealingPotion : i >= hm ? ItemID.GreaterHealingPotion : ItemID.HealingPotion, ItemID.IronskinPotion, ItemID.RegenerationPotion, ItemID.SwiftnessPotion };
		if (i >= At("eater")) l.Add(ItemID.EndurancePotion);
		if (i >= At("bee")) { l.Add(ItemID.WrathPotion); l.Add(ItemID.RagePotion); }
		if (i >= hm) l.Add(ItemID.LifeforcePotion);
		if (cls is null or "ranged") l.Add(ItemID.ArcheryPotion);
		if (cls is null or "magic") { l.Add(ItemID.MagicPowerPotion); l.Add(ItemID.ManaRegenerationPotion); }
		if (cls is null or "summon") l.Add(ItemID.SummoningPotion);
		// the station for flasks is sold by the Witch Doctor, he comes after the Queen Bee
		if (cls is "melee" && i > At("bee")) l.Add(i < hm ? ItemID.FlaskofFire : WorldGen.crimson ? ItemID.FlaskofIchor : ItemID.FlaskofCursedFlames);
		return l;
	}

	// ---------- chapters ----------
	/// <summary>First page: the creature takes most of it, the title and the first words are written around it.</summary>
	private static void Portrait(string art, string name, string sub, string text, float size = 1)
	{
		bool wide = Art.Get(art) is { } shape && shape.w > shape.h;
		New(0);
		int seed = rng.Next(1000);
		var head = new Heading(name, .74f, seed);
		bool right = rng.Next(3) == 0;
		float hx = right ? Page.Width - head.W - R(0, 10) : R(-6, 14);
		if (Art.Has(art))
		{
			// a longer text needs more paper beside the drawing
			float k = wide ? 1.03f : size * (text.Length > 170 ? .76f : text.Length > 90 ? .82f : text.Length > 50 ? .90f : 1);
			var q = Art.Fit(art, Page.Width * 1.02f * k, (Page.Height - 40) * k);
			float x = (Page.Width - q.X) * (right ? R(0, .25f) : R(.75f, 1)) + (right ? -10 : 10), y = Math.Max(34, Page.Height - q.Y - R(0, 14));
			Put(new Drawing(art, q.X, q.Y, false, seed), x, y);
			sheet.Mark(art, x, y, q.X, q.Y, false, 7);
		}
		Put(head, hx, R(0, 6));
		sheet.Mark(hx, 0, head.W, head.H + 4);
		float sw = Book.Width(sub, .88f);
		var s = new TextBlock(sub, .88f, Book.Faded, Page.Width, after: 0) { W = sw };
		float sx = right ? Math.Max(0, hx - sw - 10) : Math.Min(Page.Width - sw, hx + head.W + 6);
		if (sub.Length > 0 && sheet.Free(Math.Max(0, sx), 10, Math.Min(sw, Page.Width - Math.Max(0, sx)), 18))
		{
			s.Tilt = R(-.04f, .04f);
			Put(s, sx, 12);
			sheet.Mark(sx, 8, sw, 24);
			// the writing begins under the name, not beside its tail
			floor = head.H + 9;
			Write(text, .90f, null, 360, wide ? 0 : sheet.RoomySide());
		}
		else
		{
			floor = head.H + 9;
			Write(sub.Length > 0 ? sub + ". " + text : text, .90f, null, 360, wide ? 0 : sheet.RoomySide());
		}
	}

	/// <summary>How this boss stands on the way: one of a pack, or one that may be left out.</summary>
	private static void Rank(Chapter c)
	{
		if (Progress.Tier(c.k).Length > 0)
			Place(w => new Pack(c.k, w), 330, 380, 424);
		if (Skips.Allowed(c.k) && !Progress.Done(c))
			Place(w => new SkipNote(c.k, w), 230, 270, 310, 360);
	}

	public static List<Page> Chapter(Chapter c)
	{
		Start(c.k);
		if (Book.Open)
			GuidePlayer.Local.Read(c.k);
		string cls = Book.Class;
		var main = c.b.FirstOrDefault(b => !b.Mini);
		// the Dragon Snatcher is described once, in the chapter of this world's evil
		var minis = c.b.Where(b => b.Mini && (c.k is not ("eater" or "brain") || (c.k == "brain") == WorldGen.crimson)).ToList();
		if (c.ev == 1)
			return Event(c);
		if (c.ev == 2)
			return c.k == "g_craft" ? Crafts(c) : Lessons(c);
		if (c.ev == 3)
			return Soul(c);
		Portrait("Boss/" + c.k, c.Name, c.Sub, c.Hint);
		if (c.k == "champ")
		{
			Rank(c);
			for (int i = 0; i < c.b.Count; i++)
			{
				var b = c.b[i];
				Block Make(float w) => new Where(b, Names(b), w);
				if (i == 0)
					Head("Where", Make, 196, 216, 240);
				else
					Place(Make, 190, 210, 236, 262);
			}
			Fight(c);
			Gear(c, cls);
			spoils = pages.Count - 1;
			foreach (var b in c.b)
				Mini(b, null);
			Rest(c, new());
			Onwards(c.k);
			return End();
		}

		if (pages.Count == 1)
			New();
		if (main != null)
		{
			Head("Prepare", w => SummonOf(main, w), 236, 270, 310, 360, 420);
			Rank(c);
			if (Tip(main) is { } tip)
				Place(w => new Note(FargoGuide.T("Tip") + ": " + tip, w), 220, 250, 290, 330, 390);
			if (c.arena != null)
				Head("Ground", w => new TextBlock(Lesson.In(c.arena), .92f, Book.Ink, w), 210, 250, 300, 360, 430);
			if (Wild.Places(main.Type).FirstOrDefault(p => Wild.View(p) != null) is { } spot)
				Place(w => new Photo(spot, main.Type, w, 7 + c.Index), 210, 230, 250);
			Fight(c);
			if (Demos.Has(-main.Type))
				Head("NormalFight", w => new Pile(new Block[] { new Demo(-main.Type, w, 215, c.Index), new TextBlock(FargoGuide.T("A2Normal"), .82f, Book.Faded, w) }, 4), 270, 300, 330);
			Data(c);
		}

		// gear for the fight in six hands: first one thing of every kind, then the second ones
		string[] cats = cls == null ? new[] { "combat", "movement", "melee", "ranged", "magic", "summon" } : new[] { "combat", cls, "movement" };
		var groups = cats.Where(c.rec.ContainsKey).Select(q => (q, sets: c.rec[q].Select(g => g.Select(GuideData.Item).Where(t => t > 0).ToArray()).Where(g => g.Length > 0).ToList())).ToList();
		var all = Enumerable.Range(0, 12).SelectMany(i => groups.Where(g => g.sets.Count > i).Select(g => (g.q, g.sets[i]))).ToList();
		// six hands never stay empty: what Fargo does not mention is taken from the official wiki
		if (all.Count is > 0 and < 6 && c.acc != null)
			foreach (string k in new[] { "D", "S", "M", "D", "S", "M" })
				if (all.Count < 6 && c.acc[cls ?? "all"][k].Select(g => Types(g).ToArray()).FirstOrDefault(g => g.Length > 0 && all.All(q => !q.Item2.Intersect(g).Any())) is { } add)
					all.Add((k == "M" ? "movement" : k == "D" && cls != null ? cls : "combat", add));
		if (all.Count > 0)
		{
			New(0);
			Put(new Wear(all.Take(6).ToList(), rng.Next(1000), theme), 0, 0);
			sheet.Mark(0, 0, Page.Width, Page.Height);
		}
		Gear(c, cls);
		if (main != null)
		{
			Head("Potions", w => new Shelf(Potions(c, cls), w), 240, 300, 360, 430);
		}

		var looted = new HashSet<int>();
		foreach (var b in c.b)
			foreach (var d in Progress.Loot(b.Type).Concat(Progress.Loot(b.Type, true)))
				looted.Add(d.Type);
		if (main != null)
			Loot(main, "Loot");
		ForSoul(c.k);
		foreach (var b in minis)
			Mini(b, "Miniboss");
		Rest(c, looted);
		Onwards(c.k);
		return End();
	}

	/// <summary>An event: how to start it, who is dangerous and what is worth taking.</summary>
	private static List<Page> Event(Chapter c)
	{
		Portrait("Boss/" + c.k, c.Name, c.Sub, c.start[FargoGuide.Russian ? 0 : 1]);
		// the whole page is free for the answer whether to go there
		if (pages.Count == 1)
			New(0);
		var it = c.it.Select(GuideData.Item).Where(t => t > 0).ToList();
		var plan = RoadMap.Of(c.k);
		if (plan != null)
		{
			// the first question is whether one has to go there at all
			int seed = rng.Next(1000);
			Head("EvWorth", w => new Verdict(plan, seed, w), 250, 290, 340, 400);
		}
		ForSoul(c.k);
		string changed = plan?.fargo != null ? Lesson.In(plan.fargo) : c.Hint;
		if (changed.Length > 0)
			Place(w => new Note(FargoGuide.T(plan?.fargo != null ? "EvChanged" : "InEternity") + ": " + changed, w), 230, 270, 320, 380);
		if (it.Count > 0)
			Place(w => new SummonLine(it, string.Join(", ", it.Select(Lang.GetItemNameValue)), w), 220, 250, 290);
		Fight(c);
		if (plan != null)
			Armed(plan, Book.Class);
		for (int i = 0; i < c.foes.Count; i++)
		{
			int n = i;
			Block Make(float w) => new Enemy(c.foes[n], n + c.Index, w);
			if (i == 0)
				Head("Foes", Make, 250, 290, 340, 400);
			else
				Place(Make, 236, 270, 310, 360, 420);
		}

		// what drops here: Fargo things first, then vanilla ones that Fargo recipes ask for
		var best = new Dictionary<int, (Drop d, int npc, bool ev)>();
		foreach (int n in c.npcs)
			foreach (bool ev in new[] { false, true })
				foreach (var d in Progress.Loot(n, ev))
					if (!best.TryGetValue(d.Type, out var o) || o.d.Rate < d.Rate)
						best[d.Type] = (d, n, ev);
		bool Good(string k) => k is not ("tile" or "vanity" or "pet" or "summon");
		var fargo = best.Keys.Where(t => GuideData.ByType.TryGetValue(t, out var e) && Good(e.c) && e.Fits(Book.Class)).OrderByDescending(t => best[t].d.Rate).ToList();
		var told = RoadMap.Pieces(c.k).SelectMany(p => p.it).Select(GuideData.Item).ToHashSet();
		var need = best.Keys.Where(t => !told.Contains(t) && !GuideData.ByType.ContainsKey(t)).Select(t => (t, use: GuideData.UsedIn(t).Where(u => GuideData.ByType[u] is { } e && e.id.StartsWith("FargowiltasSouls/") && Good(e.c) && e.Fits(Book.Class)).ToList())).Where(q => q.use.Count is > 0 and < 7).OrderByDescending(q => best[q.t].d.Rate).Take(16).ToList();
		void List(string head, IEnumerable<(int t, int use)> l)
		{
			foreach (var (t, use) in l)
			{
				int seed = note++;
				Block Make(float w) => new Trophy(t, best[t].npc, best[t].d, best[t].ev, use, seed, w);
				if (head != null)
					Head(head, Make, 330, 370, 420);
				else
					Place(Make, 316, 350, 390, 430);
				head = null;
			}
		}
		List("EventLoot", fargo.Select(t => (t, 0)));
		List("EventNeed", need.Select(q => (q.t, q.use[0])));
		// what drops here is told together with the spoils and never beside the weapons one should come with
		var loot = facts.Where(q => q.a > 0).ToList();
		facts.RemoveAll(q => q.a > 0);
		Batch(loot.Select(q => { int seed = note++; return (Func<float, Block>)(w => new Fact(q, seed, w)); }), "EventMore", false, new[] { 206f, 230, 250 });
		var shelf = Potions(GuideData.Chapters.Find(q => q.k == (c.after ?? "eye").Split(',')[0]) ?? GuideData.Chapters.Find(q => q.k == "prime"), Book.Class);
		Head("Potions", w => new Shelf(shelf, w), 240, 300, 360, 430);
		Onwards(c.k);
		return End();
	}

	/// <summary>Creature, arrow, its drop, and what the drop is good for.</summary>
	private class Trophy : Block
	{
		private readonly int item, npc, use, seed;
		private readonly string rate;
		private readonly bool ev;
		private readonly List<string> name, text;
		private readonly float tx, m;
		public Trophy(int item, int npc, Drop d, bool ev, int use, int seed, float w)
		{
			this.item = item;
			this.npc = npc;
			this.use = use;
			this.seed = seed;
			this.ev = ev;
			W = w;
			m = 62 + seed * 13 % 26;
			tx = m + 122;
			rate = Pct(d.Rate);
			name = Fit(Lang.GetItemNameValue(item), W - tx, .98f);
			text = Fit(use > 0 ? FargoGuide.T("For", Lang.GetItemNameValue(use)) : Info.Effect(item), W - tx - (use > 0 ? 50 : 0), .86f);
			H = Math.Max(m + 8, name.Count * 22.5f + 6 + Math.Max(text.Count * 20, use > 0 ? 46 : 0) + (ev ? 20 : 0)) + 4;
			Tilt = Lean(seed, .024f);
		}
		public override void Draw(float x, float y)
		{
			var c = Book.Accent;
			Book.Mob(npc, x, y, m, m);
			Book.Arrow(x + m + 4, y + m * .55f, x + m + 50, y + m * .5f, seed % 2 == 0 ? .3f : -.3f, c, 2, seed);
			Book.Text(rate, x + m + 27 - Book.Width(rate, .86f) / 2, y + (seed % 2 == 0 ? m * .08f : m * .72f), .86f, c);
			if (seed % 3 == 0)
				Book.Blot(x + m + 48, y, 74, 72, seed, .36f);
			Book.Thing(item, x + m + 52, y + 4, 62, 62);
			for (int i = 0; i < name.Count; i++)
				Book.Text(name[i], x + tx, y - 1 + i * 22.5f, .98f, ev ? Book.Teal : Book.Ink);
			float ty = y + name.Count * 22.5f + 6;
			if (seed % 4 != 1)
				Book.Under(x + tx, ty - 5, name.Max(q => Book.Width(q, .98f)), ev ? Book.Teal : c, 1.6f, seed);
			if (ev)
			{
				string s = FargoGuide.T("Stamp");
				Book.Text(s, x + tx + 6, ty + 1, .72f, Book.Teal);
				Book.Frame(x + tx + 1, ty, Book.Width(s, .72f) + 10, 17, Book.Teal, 1.2f, seed);
				ty += 20;
			}
			for (int i = 0; i < text.Count; i++)
				Book.Text(text[i], x + tx + (i * 5 + seed) % 5, ty + i * 20, .86f, use > 0 ? Book.Faded : Book.Ink);
			if (use > 0)
				Book.Thing(use, x + W - 48, ty - 2, 46, 46);
		}
	}

	/// <summary>Creature with a couple of words about it and an arrow.</summary>
	private class Enemy : Block
	{
		private readonly int npc, i;
		private readonly string name;
		private readonly List<string> text;
		private readonly float m, ns;
		public Enemy(Foe f, int i, float w)
		{
			this.i = i;
			W = w;
			npc = f.npc;
			m = Math.Min(w * .36f, 78 + i * 17 % 34);
			name = Lang.GetNPCNameValue(npc);
			ns = Math.Min(1.08f, 1.08f * (W - m - 30) / Math.Max(1, Book.Width(name, 1.08f)));
			text = Fit(f.Text, W - m - 26, .92f);
			H = Math.Max(m, 28 + text.Count * 21.4f) + 4;
			Tilt = Lean(i * 3 + 1, .024f);
		}
		public override void Draw(float x, float y)
		{
			bool right = i % 2 == 1;
			float mx = right ? x + W - m : x, tx = right ? x : x + m + 26, tw = W - m - 26, nw = Book.Width(name, ns);
			if (i % 3 != 1)
				Book.Blot(mx - 4, y - 4, m + 8, m + 6, i, .32f);
			Book.Mob(npc, mx, y, m, m, max: 2, flip: right);
			Book.Text(name, right ? tx + tw - nw : tx, y - 2, ns, Book.Accent);
			Book.Under(right ? tx + tw - nw : tx, y + 22, nw, Book.Accent, 1.7f, i);
			for (int q = 0; q < text.Count; q++)
				Book.Text(text[q], tx + (q * 5 + i) % 6, y + 28 + q * 21.4f, .92f, Book.Ink);
			Book.Arrow(right ? tx + tw + 3 : tx - 4, y + 12, right ? mx + 4 : mx + m - 2, y + m * .42f, right ? -.35f : .35f, Book.Accent, 1.9f, i);
		}
	}

	private class Where : Block
	{
		private readonly Boss b;
		private readonly List<string> name, text;
		public Where(Boss b, string s, float w)
		{
			this.b = b;
			W = w;
			name = Fit(b.Name, W - 48, 1f);
			text = Fit(s, W - 48, .86f);
			H = name.Count * 23 + text.Count * 20 + 4;
			Tilt = Lean(b.Type, .03f);
		}
		public override void Draw(float x, float y)
		{
			if (Book.Head(b.Type) is { } t)
			{
				float s = Math.Min(1.3f, 42f / Math.Max(t.Width, t.Height));
				Book.Blot(x - 4, y - 2, 50, 48, b.Type, .4f);
				Book.Img(t, x + 21 - t.Width * s / 2, y + 22 - t.Height * s / 2, t.Width * s, t.Height * s, Color.White);
			}
			Text(name, x + 48, y - 2, 1f, 23, Book.Accent);
			Text(text, x + 48, y + name.Count * 23 - 1, .86f, 20, Book.Ink);
		}
	}

	private static void Mini(Boss b, string sub)
	{
		Portrait("Boss/" + b.art, b.Name, sub != null ? FargoGuide.T(sub) : "", "", .90f);
		floor = 40;
		Place(w => SummonOf(b, w), 210, 250, 300, 360, 420);
		floor = 40;
		Loot(b);
	}

	private static void Rest(Chapter c, HashSet<int> looted)
	{
		var all = GuideData.Items.Where(e => e.Stage == c.Index && e.Fits(Book.Class)).ToList();
		var craft = all.Where(e => e.cr == 1 && GuideData.Recipes(e.Type).Count > 0).ToList();
		var found = all.Where(e => !craft.Contains(e) && !looted.Contains(e.Type) && !ItemID.Sets.BossBag[e.Type]).ToList();
		var good = craft.Where(e => order.Contains(e.c)).ToList();
		if (good.Count > 0)
			Items(good, c.b.Count > 0 ? "CraftNew" : "CraftNow");
		if (found.Any(e => order.Contains(e.c)))
			Items(found.Where(e => order.Contains(e.c)).ToList(), "Found");
		var extra = all.Where(e => !order.Contains(e.c) && !looted.Contains(e.Type)).ToList();
		if (extra.Count > 0)
			Items(extra);
	}

	public static List<Page> Contents()
	{
		Start("contents");
		var l = GuideData.Chapters;
		// the very first thing in the book is the way that lies ahead
		New(0);
		Put(new Heading(FargoGuide.T("Way"), .70f, 5), 20, 0);
		sheet.Mark(0, 0, Page.Width, 52);
		var left = new WayMap(0);
		Put(left, 0, 0);
		left.Occupy(sheet, 0, 0);
		Put(new Further(global::FargoGuide.Lore.Road, -1, FargoGuide.T("Road"), FargoGuide.T("RoadSay"), 4, 300), 60, 436);
		sheet.Mark(50, 430, 320, 54);
		New(0);
		var right = new WayMap(1);
		Put(right, 0, 0);
		right.Occupy(sheet, 0, 0);
		Put(new WayCount(right, 330), 40, 434);
		sheet.Mark(30, 430, 350, 54);
		OtherWays();

		New(0);
		var title = new Heading(FargoGuide.T("Contents"), .62f, 5);
		Put(title, 20, 0);
		sheet.Mark(0, 0, Page.Width, 50);
		float y = 56;
		void Line(int i)
		{
			if (y + 34 > Page.Height)
			{
				New(0);
				y = 6;
			}
			Put(new ContentsLine(i), (i * 7 + 3) % 9 - 4, y);
			sheet.Mark(0, y, Page.Width, 33);
			y += 33 + i % 3;
		}
		int shown = Math.Min(GuideData.Bosses, GuideConfig.Instance.ShowAllChapters ? GuideData.Bosses : Progress.Top() + 2);
		for (int i = 0; i < shown; i++)
			Line(i);
		if (pages.Count == 3)
		{
			New(0);
			y = 6;
		}
		if (y > 380)
		{
			New(0);
			y = 6;
		}
		// the handbook goes before the events: it is needed first
		Put(new Heading(FargoGuide.T("Handbook"), .50f, 11), 6, y);
		sheet.Mark(0, y, Page.Width, 42);
		y += 44;
		for (int i = GuideData.Handbook; i < GuideData.Souls; i++)
			if (Progress.Unlocked(i))
				Line(i);
		var ev = GuideData.Menu.SelectMany(m => m).Where(i => i >= GuideData.Bosses && i < GuideData.Handbook && Progress.Unlocked(i)).ToList();
		if (ev.Count > 0)
		{
			if (y > 400)
			{
				New(0);
				y = 6;
			}
			Put(new Heading(FargoGuide.T("Events"), .50f, 8), 6, y);
			sheet.Mark(0, y, Page.Width, 42);
			y += 44;
			foreach (int i in ev)
				Line(i);
		}
		if (y > 380)
		{
			New(0);
			y = 6;
		}
		Put(new Heading(FargoGuide.T("Menu_souls"), .50f, 13), 6, y);
		sheet.Mark(0, y, Page.Width, 42);
		y += 44;
		for (int i = GuideData.Souls; i < l.Count; i++)
			Line(i);
		floor = y + 4;
		last = Vector2.Zero;
		Head("HowTo", w => new TextBlock(FargoGuide.T("HowToText"), .90f, Book.Ink, w), 300, 340, 390, 430);
		Place(_ => new Toggle(FargoGuide.T("ShowAll"), () => GuideConfig.Instance.ShowAllChapters, () => { var q = GuideConfig.Instance; q.ShowAllChapters = !q.ShowAllChapters; q.SaveChanges(null, null, true, false); }), 436);
		Place(_ => new Toggle(FargoGuide.T("ShowTricks"), () => GuideConfig.Instance.ShowTricks, () => { var q = GuideConfig.Instance; q.ShowTricks = !q.ShowTricks; q.SaveChanges(null, null, true, false); }), 436);
		Place(_ => new Toggle(FargoGuide.T("ShowOpening"), () => GuideConfig.Instance.ShowOpening, () => { var q = GuideConfig.Instance; q.ShowOpening = !q.ShowOpening; q.SaveChanges(null, null, true, false); }), 436);
		return End();
	}

	private static string Station(int tile) => Stations.Name(tile);
}
