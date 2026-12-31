using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>
/// The way of another mod: its bosses in the order of Boss Checklist. The Soul of Eternity does not need them, but the mod itself goes on through them.
/// Which of them open something is found out from recipes and from the words about how to call the next one.
/// </summary>
internal static class Branches
{
	public class Stop
	{
		public ChecklistLink.Entry E;
		/// <summary>Bosses that can not be called without this one, and how many things of its mod are made of its loot.</summary>
		public List<string> Opens = new();
		public int Made;
		public string Need => Opens.Count > 0 || Made >= 10 ? "must" : Made > 0 ? "good" : "free";
	}

	private static Dictionary<string, List<Stop>> all;
	private static int count;

	/// <summary>Mods with bosses of their own, the mod with most bosses first.</summary>
	public static Dictionary<string, List<Stop>> All
	{
		get
		{
			var l = ChecklistLink.Entries;
			if (all != null && count == l.Count)
				return all;
			count = l.Count;
			all = l.Where(e => e.Branch).GroupBy(e => e.Mod).OrderByDescending(g => g.Count()).ToDictionary(g => g.Key, g => g.OrderBy(e => e.At).Select(e => new Stop { E = e }).ToList());
			foreach (var way in all.Values)
			{
				var loot = way.ToDictionary(s => s, s => s.E.Npcs.SelectMany(n => Progress.Loot(n).Concat(Progress.Loot(n, true))).Select(d => d.Type).ToHashSet());
				foreach (var s in way)
				{
					// only what nobody else gives makes a boss necessary
					var own = loot[s].Where(t => t >= ItemID.Count && !ItemID.Sets.BossBag[t] && GuideData.Recipes(t).Count == 0 && !way.Any(o => o != s && loot[o].Contains(t)) && Sources.Shop(t) == 0 && Sources.Drops(t).All(d => s.E.Npcs.Contains(d.npc))).ToHashSet();
					var made = new HashSet<int>(own);
					for (int round = 0; round < 6; round++)
					{
						int was = made.Count;
						foreach (int t in made.ToList().SelectMany(GuideData.AnyUse).Distinct())
							if (!made.Contains(t) && GuideData.Recipes(t).All(r => r.requiredItem.Any(q => GuideData.Variants(r, q.type).All(made.Contains))))
								made.Add(t);
						if (made.Count == was)
							break;
					}
					made.ExceptWith(own);
					s.Made = made.Count(t => ContentSamples.ItemsByType[t] is var i && (i.damage > 0 || i.accessory || i.defense > 0));
					foreach (var o in way)
						if (o != s && o.E.At >= s.E.At && (o.E.Call.Any(t => made.Contains(t) || own.Contains(t)) && !o.E.Call.Any(t => t > 0 && !made.Contains(t) && !own.Contains(t)) || s.E.Name.Length > 4 && o.E.Info.Contains(s.E.Name, StringComparison.OrdinalIgnoreCase)))
							s.Opens.Add(o.E.Name);
				}
			}
			return all;
		}
	}
	public static void Forget() => all = null;

	public static string Title(string mod) => ModLoader.TryGetMod(mod, out var m) ? Info.Clean(m.DisplayName) : mod;

	/// <summary>The step up to which the reader may know what comes.</summary>
	public static int Sight => GuideConfig.Instance.ShowAllChapters ? 99 : Armory.Step(GuideData.Chapters[Progress.Top()].k);

	/// <summary>The first boss of the way that is still alive and can be fought by now, or null.</summary>
	public static Stop Next(List<Stop> way) => way.FirstOrDefault(s => !s.E.Down && !Skips.Is(s.E.Key) && s.E.Boss && s.E.Step < Armory.Step(GuideData.Chapters[Progress.Next()].k)) ?? way.FirstOrDefault(s => !s.E.Down && !Skips.Is(s.E.Key) && s.E.Step < Armory.Step(GuideData.Chapters[Progress.Next()].k));

	/// <summary>Bosses of other mods that are worth a visit right after this step.</summary>
	public static List<Stop> After(int step) => All.Values.SelectMany(l => l).Where(s => s.E.Boss && s.E.Step == step).ToList();

	/// <summary>The chapter after which a stop stands on the main way.</summary>
	public static int Anchor(Stop s) => GuideData.Chapters.FindLastIndex(GuideData.Bosses - 1, c => c.k is not "hm" && !(c.k is "eater" or "brain" && c.k == "brain" != WorldGen.crimson) && Armory.Step(c.k) == s.E.Step);

	/// <summary>The next boss that everybody meets: there the ways come together again.</summary>
	public static int Joins(int step) => GuideData.Chapters.FindIndex(0, GuideData.Bosses, c => Armory.Step(c.k) > step && c.k is not "hm" && !(c.k is "eater" or "brain" && c.k == "brain" != WorldGen.crimson) && RoadMap.Need(c.k) is "must" or "soul");

	public static string About(Stop s)
	{
		string a = s.E.Name + "\n" + FargoGuide.T("BranchAfter", GuideData.Chapters[s.E.After].Name) + "\n";
		if (s.Opens.Count > 0)
			a += FargoGuide.T("BranchOpens", string.Join(", ", s.Opens.Take(4))) + "\n";
		if (s.Made > 0)
			a += FargoGuide.T("BranchMade", s.Made) + "\n";
		return a + FargoGuide.T(s.Need == "must" ? "BranchMust" : s.Made > 0 ? "BranchGood" : "BranchFree");
	}

	/// <summary>Face of a boss from the map, or the creature itself.</summary>
	public static void Face(Stop s, float cx, float cy, float size)
	{
		int n = s.E.Npcs[0];
		if (s.E.Npcs.Select(Book.Head).FirstOrDefault(t => t != null) is { } face)
			Book.Pixels(face, null, cx, cy, size, size, 2.6f);
		else
			Book.Mob(n, cx - size / 2, cy - size / 2, size, size, link: false, exact: true);
	}
}

/// <summary>A piece of the picture from top to bottom: a boss of the main way, a loop with bosses of the mod that goes off and comes back, or a part of the main way without them.</summary>
internal record Stretch(int Chapter, List<Branches.Stop> Loop)
{
	public const float Node = 42, Row = 94, Gap = 24;
	public const int Wide = 4;
	public float H => Loop != null ? (Loop.Count + Wide - 1) / Wide * Row + 10 : Chapter >= 0 ? Node : Gap;
}

/// <summary>The main way runs down at the edge, the bosses of the mod go off from it and join it again at the next boss.</summary>
internal class BranchMap : Block
{
	private const float Trunk = 24, Left = 58;
	private readonly List<Stretch> l;
	private readonly Branches.Stop next;
	private readonly float cell;
	public BranchMap(List<Stretch> l, Branches.Stop next, float w)
	{
		(this.l, this.next, W) = (l, next, w);
		H = l.Sum(p => p.H);
		cell = (w - Left) / Stretch.Wide;
	}
	private Vector2 At(int i) => new(Left + (i / Stretch.Wide % 2 == 0 ? i % Stretch.Wide : Stretch.Wide - 1 - i % Stretch.Wide) * cell + cell / 2, i / Stretch.Wide * Stretch.Row + 28);

	public override void Draw(float x, float y)
	{
		left0 = x;
		for (int i = 0; i < l.Count; i++)
		{
			var p = l[i];
			// the main way itself
			bool passed = l.Skip(i).FirstOrDefault(q => q.Chapter >= 0) is { } to && Behind(to.Chapter);
			if (p.Chapter < 0 || p.Loop != null)
			{
				var c = (passed ? Book.Accent : Book.Faded) * .75f;
				if (p.Loop != null)
					Book.Line(new[] { new Vector2(x + Trunk, y - 4), new Vector2(x + Trunk + 2, y + p.H / 2), new Vector2(x + Trunk, y + p.H + 4) }, c, passed ? 2.8f : 2f, i, .5f);
				else
					for (float q = 0; q < p.H - 4; q += 9)
						Book.Line(new[] { new Vector2(x + Trunk, y + q), new Vector2(x + Trunk, y + q + 5) }, c, 2f, i, .2f);
			}
			if (p.Loop != null)
				Loop(p.Loop, x, y, p.H, i);
			y += p.H;
		}
		y -= H;
		foreach (var p in l)
		{
			if (p.Chapter >= 0)
				Main(p.Chapter, x, y);
			y += p.H;
		}
	}

	private static bool Behind(int c) => Progress.Tier(GuideData.Chapters[c].k) is { Length: > 0 } t ? t.All(k => Progress.Done(GuideData.Chapters.Find(q => q.k == k))) : Progress.Done(GuideData.Chapters[c]);

	private static void Main(int c, float x, float y)
	{
		var ch = GuideData.Chapters[c];
		var tier = Progress.Tier(ch.k);
		bool known = Armory.Step(ch.k) <= Branches.Sight, on = Book.In(x, y, 300, Stretch.Node - 2);
		string name = !known ? "?" : tier.Length == 0 ? ch.Name : FargoGuide.T(tier[0] == "twins" ? "PackMechName" : "PackLateName");
		float tx = x + Trunk + 24;
		if (!known)
		{
			Book.Ring(x + Trunk - 12, y + 8, 24, 24, Book.Faded, 1.5f, c, 1.08f);
			Book.Text("?", x + Trunk - Book.Width("?", .8f) / 2, y + 10, .8f, Book.Faded);
			return;
		}
		if (tier.Length == 0)
			Book.Icon(c, x + Trunk, y + 20, 36);
		else
		{
			for (int i = 0; i < 3; i++)
				Book.Icon(GuideData.Chapters.FindIndex(q => q.k == tier[i]), x + 14 + i * 24, y + 20, 26);
			tx = x + 82;
		}
		if (Behind(c))
			Book.Over(() => Book.Medal("Done", x + Trunk + 13, y + 33, Color.White));
		Book.Text(name, tx, y + 9, .80f, on ? Book.Red : Book.Faded);
		if (on)
			Book.LeadTo(c, name);
	}

	/// <summary>A line of the pen without corners.</summary>
	private static Vector2[] Curve(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
	{
		var l = new Vector2[13];
		for (int i = 0; i < l.Length; i++)
		{
			float t = i / 12f, u = 1 - t;
			l[i] = a * (u * u * u) + b * (3 * u * u * t) + c * (3 * u * t * t) + d * (t * t * t);
		}
		return l;
	}

	private void Loop(List<Branches.Stop> l, float x, float y, float h, int seed)
	{
		var o = new Vector2(x, y);
		Color Tone(Branches.Stop s) => (s.E.Down ? Book.Accent : Book.Faded) * .8f;
		// off from the main way, along the bosses and back to it
		var a = o + At(0);
		Book.Line(Curve(o + new Vector2(Trunk + 6, -10), o + new Vector2(Trunk + 14, 14), a - new Vector2(60, 0), a - new Vector2(28, 0)), Tone(l[0]), 2f, seed, .3f);
		for (int i = 0; i + 1 < l.Count; i++)
		{
			Vector2 p = o + At(i), q = o + At(i + 1);
			float side = i / Stretch.Wide % 2 == 0 ? 1 : -1;
			if (i / Stretch.Wide == (i + 1) / Stretch.Wide)
				Book.Line(new[] { p + new Vector2(27 * side, 0), (p + q) / 2 + new Vector2(0, i % 2 == 0 ? 2 : -2), q - new Vector2(27 * side, 0) }, Tone(l[i]), 2f, seed + i, .4f);
			else
				Book.Line(Curve(p + new Vector2(27 * side, 0), p + new Vector2(62 * side, 8), q + new Vector2(62 * side, -8), q + new Vector2(27 * side, 0)), Tone(l[i]), 2f, seed + i, .3f);
		}
		int n = l.Count - 1;
		var e = o + At(n);
		bool right = n / Stretch.Wide % 2 == 0;
		var home = new Vector2(x + Trunk + 12, y + h + 8);
		float under = y + h - 2;
		if (right)
		{
			// around the name and back under the whole row
			var turn = new Vector2(e.X + 6, under);
			Book.Line(Curve(e + new Vector2(27, 0), e + new Vector2(66, 4), new Vector2(e.X + 62, under), turn), Tone(l[n]), 2f, seed + n, .3f);
			Book.Line(Curve(turn, new Vector2((turn.X + home.X) / 2, under), new Vector2(home.X + 30, under), home), Tone(l[n]), 2f, seed + n + 1, .3f);
		}
		else
			Book.Line(Curve(e - new Vector2(27, 0), e + new Vector2(-62, 6), new Vector2(home.X + 26, under - 14), home), Tone(l[n]), 2f, seed + n, .3f);
		for (int i = 0; i < l.Count; i++)
			Stop(l[i], o + At(i), i);
		if (l.Count <= 2 && l.All(s => s.E.Step <= Branches.Sight || s.E.Down))
			Beside(l, x + Left + l.Count * cell + 34, y - 6);
	}

	/// <summary>Beside a short row there is room to say how to call them and what they are good for.</summary>
	private void Beside(List<Branches.Stop> l, float x, float y)
	{
		float room = Math.Min(230, W - (x - left0) - 2);
		foreach (var s in l)
		{
			var call = s.E.Call.Where(i => i > 0 && ContentSamples.ItemsByType.ContainsKey(i)).Take(2).ToList();
			float tx = x + (call.Count > 0 ? call.Count * 30 + 4 : 0);
			for (int i = 0; i < call.Count; i++)
				Book.Thing(call[i], x + i * 30, y + 4, 28, 28);
			float w = room - (tx - x), a = .74f, b = .7f;
			var name = Fit(s.E.Name, w, ref a, 1);
			if (a < .66f)
			{
				a = .7f;
				name = Fit(s.E.Name, w, ref a, 2);
			}
			int lines = l.Count == 1 ? 4 : 3 - name.Count;
			Text(name, tx, y, a, 15.6f, Book.Ink);
			Text(Fit(s.Opens.Count > 0 ? FargoGuide.T("BranchOpens", string.Join(", ", s.Opens.Take(2))) : s.Made > 0 ? FargoGuide.T("BranchMade", s.Made) : FargoGuide.T("BranchFree"), w, ref b, lines), tx, y + name.Count * 15.8f + .6f, b, 16, Book.Faded);
			y += 54;
		}
	}
	private float left0;

	private void Stop(Branches.Stop s, Vector2 c, int i)
	{
		bool on = Book.In(c.X - cell / 2 + 2, c.Y - 27, cell - 4, 62), left = Skips.Is(s.E.Key) && !s.E.Down;
		if (s.E.Step > Branches.Sight && !s.E.Down)
		{
			Book.Ring(c.X - 14, c.Y - 14, 28, 28, Book.Faded * .8f, 1.6f, i, 1.08f);
			Book.Text("?", c.X - Book.Width("?", .92f) / 2, c.Y - 11, .92f, Book.Faded);
			if (on)
				Book.HoverText = FargoGuide.T("WayUnknown");
			return;
		}
		if (s == next || i % 2 == 0)
			Book.Blot(c.X - 27, c.Y - 25, 54, 50, i, s == next ? .5f : .24f);
		if (s.Need == "must" || on || s == next)
			Book.Ring(c.X - 26, c.Y - 25, 52, 50, on || s == next ? Book.Red : RoadMap.Paint("must") * .8f, s == next ? 2.6f : 1.7f, i, s == next ? 1.9f : 1.12f);
		Branches.Face(s, c.X, c.Y, s.E.Mini ? 28 : 38);
		if (s.E.Down)
			Book.Over(() => Book.Medal("Done", c.X + 15, c.Y + 13, Color.White));
		else if (left)
			Book.Over(() => Book.Line(new[] { new Vector2(c.X - 17, c.Y + 13), new Vector2(c.X + 17, c.Y - 13) }, Book.Faded, 2.6f, i, .4f));
		var name = Fit(s.E.Name, cell - 6, .68f).Take(2).ToList();
		for (int n = 0; n < name.Count; n++)
			Book.Text(name[n], c.X - Book.Width(name[n], .68f) / 2, c.Y + 25 + n * 14.5f, .68f, on || s == next ? Book.Red : Book.Ink);
		// the one that is next may be left out if nothing depends on him
		if (s.Need != "must" && !s.E.Down && (s == next || left))
		{
			string word = FargoGuide.T(left ? "SkipBackShort" : "SkipShort");
			float w = Book.Width(word, .66f), by = c.Y + 26 + name.Count * 14.5f;
			bool over = Book.In(c.X - w / 2 - 3, by, w + 6, 15);
			Book.Text(word, c.X - w / 2, by, .66f, over ? Book.Red : Book.Teal);
			Book.Under(c.X - w / 2, by + 14, w, (over ? Book.Red : Book.Teal) * .8f, 1.1f, i);
			if (Book.Press(c.X - w / 2 - 3, by, w + 6, 15))
				Skips.Set(s.E.Key, !left);
		}
		if (!on)
			return;
		string about = Branches.About(s);
		if (Wild.Has(s.E.Npcs[0]))
			Book.Lead(-s.E.Npcs[0], about);
		else
			Book.HoverText = about;
	}
}

/// <summary>A boss of another mod that can be fought now: a short line at the end of a chapter.</summary>
internal class SideBoss : Block
{
	private readonly Branches.Stop s;
	private readonly List<string> text;
	private readonly int seed;
	public SideBoss(Branches.Stop s, int seed, float w)
	{
		(this.s, this.seed, W) = (s, seed, w);
		text = Fit(s.E.Name + ": " + FargoGuide.T("GearMod", Branches.Title(s.E.Mod)) + ". " + (s.Opens.Count > 0 ? FargoGuide.T("BranchOpens", string.Join(", ", s.Opens.Take(2))) : FargoGuide.T(s.Made > 0 ? "BranchGood" : "BranchFree")), w - 48, .82f);
		H = Math.Max(40, text.Count * 18.8f) + 4;
	}
	public override void Draw(float x, float y)
	{
		Branches.Face(s, x + 20, y + 20, 36);
		if (s.E.Down)
			Book.Over(() => Book.Medal("Done", x + 34, y + 32, Color.White));
		Text(text, x + 48, y + 1, .82f, 18.8f, Book.Ink);
		if (Book.In(x, y, W, H - 4))
		{
			if (Wild.Has(s.E.Npcs[0]))
				Book.Lead(-s.E.Npcs[0], Branches.About(s));
			else
				Book.HoverText = Branches.About(s);
		}
	}
}

internal static partial class Pages
{
	/// <summary>Right after the main way: one path for every mod that brings bosses of its own.</summary>
	private static void OtherWays()
	{
		int from = pages.Count;
		foreach (var (mod, way) in Branches.All)
		{
			var next = Branches.Next(way);
			var l = new List<Stretch>();
			foreach (var g in way.GroupBy(s => s.E.Step).OrderBy(g => g.Key))
			{
				int a = Branches.Anchor(g.First()), b = Branches.Joins(g.Key);
				if (l.Count == 0 || l[^1].Chapter != a)
				{
					// between two loops the main way goes on alone
					if (l.Count > 0)
						l.Add(new Stretch(-1, null));
					l.Add(new Stretch(a, null));
				}
				// a long loop is told in parts of two rows
				foreach (var part in g.Chunk(Stretch.Wide * 3))
					l.Add(new Stretch(-1, part.ToList()));
				if (b >= 0)
					l.Add(new Stretch(b, null));
			}
			var head = new Heading(Branches.Title(mod), .56f, 7 + mod.Length);
			var t = new TextBlock(FargoGuide.T("BranchText", way.Count(s => s.E.Down), way.Count), .80f, Book.Ink, 424);
			for (int at = 0; at < l.Count;)
			{
				New(0);
				float y = 0;
				if (at == 0)
				{
					Put(head, 12, 0);
					Put(t, 6, head.H + 2);
					y = head.H + t.H + 10;
				}
				var part = new List<Stretch>();
				float h = 0;
				// a loop always stands together with the boss it goes off from
				if (l[at].Loop != null)
				{
					part.Add(new Stretch(l.Take(at).Last(p => p.Chapter >= 0).Chapter, null));
					h = Stretch.Node;
				}
				while (at < l.Count && (h + l[at].H + (at + 1 < l.Count && l[at].Chapter >= 0 && l[at + 1].Loop != null ? l[at + 1].H : 0) <= Page.Height - y || part.Count < 2))
				{
					h += l[at].H;
					part.Add(l[at++]);
				}
				while (part.Count > 0 && part[^1].Chapter < 0 && part[^1].Loop == null)
					part.RemoveAt(part.Count - 1);
				Put(new BranchMap(part, next, 432), 2, y);
				sheet.Mark(0, 0, Page.Width, Math.Min(Page.Height, y + h + 4));
			}
		}
		// the contents begin on a left page: what can be done now fills the place before them
		if ((pages.Count - from) % 2 == 0)
			return;
		New(0);
		var title = new Heading(FargoGuide.T("BranchNow"), .50f, 3);
		Put(title, 16, 0);
		sheet.Mark(0, 0, Page.Width, title.H + 6);
		floor = title.H + 8;
		last = Vector2.Zero;
		var now = Branches.All.Values.Select(Branches.Next).Where(s => s != null).Take(5).ToList();
		if (now.Count == 0)
			Place(w => new TextBlock(FargoGuide.T("BranchLater"), .90f, Book.Ink, w), 400);
		for (int i = 0; i < now.Count; i++)
		{
			int n = i;
			Place(w => new SideBoss(now[n], n, w), 400, 424);
		}
		Place(w => new TextBlock(FargoGuide.T("BranchHow"), .84f, Book.Faded, w), 400);
	}
}
