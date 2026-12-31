using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace FargoGuide;

/// <summary>One piece of a handbook page: a heading, a text, a taped note, a thing with an explanation or a plan of a building.</summary>
internal class Lesson
{
	/// <summary>Heading of a new section, it stands above this piece.</summary>
	public string[] h;
	public string[] t, name;
	/// <summary>Things: any of them will do, they take turns.</summary>
	public List<string> it;
	public Scheme scheme;
	/// <summary>Kinds of arenas to choose from.</summary>
	public List<ArenaKind> arenas;
	/// <summary>Bosses and their money.</summary>
	public List<Purse> income;
	/// <summary>A townsperson instead of a thing.</summary>
	public System.Text.Json.JsonElement n;
	/// <summary>Name of a town and who lives there, with prices in percent.</summary>
	public string[] town;
	/// <summary>The pylon of this town.</summary>
	public string pylon;
	public List<Resident> who;
	public List<string[]> l;
	/// <summary>1: taped paper instead of plain writing.</summary>
	public int note;
	/// <summary>1: every thing is shown, they do not take turns.</summary>
	public int all;
	/// <summary>1: start from a clean page.</summary>
	public int page;
	public static string In(string[] s) => s == null ? "" : s[FargoGuide.Russian ? 0 : 1];
}

internal class Resident
{
	public System.Text.Json.JsonElement n;
	public int p;
	public static int Type(System.Text.Json.JsonElement e) => e.ValueKind == System.Text.Json.JsonValueKind.Number ? e.GetInt32() : e.ValueKind == System.Text.Json.JsonValueKind.String && Terraria.ModLoader.ModContent.TryFind(e.GetString(), out Terraria.ModLoader.ModNPC m) ? m.Type : 0;
}

/// <summary>Town of the plan: its biome, who lives there and what their prices are.</summary>
internal class Town : Block
{
	private readonly string name;
	private readonly List<(int npc, int p)> who;
	private readonly int seed;
	private const float Step = 62;
	private readonly int pylon;
	public Town(Lesson q, int seed)
	{
		this.seed = seed;
		name = Lesson.In(q.town);
		who = q.who.Select(r => (Resident.Type(r.n), r.p)).Where(r => r.Item1 > 0).ToList();
		pylon = GuideData.Item(q.pylon);
		W = Math.Max(who.Count * Step + 4, Book.Width(name, .98f) + 8 + (pylon > 0 ? 38 : 0));
		H = 112;
		Tilt = Lean(seed, .014f);
	}
	public override void Draw(float x, float y)
	{
		Book.Text(name, x + 2, y, .98f, Book.Accent);
		Book.Under(x + 2, y + 22, Book.Width(name, .98f), Book.Accent, 1.6f, seed);
		if (pylon > 0)
			Book.Thing(pylon, x + Book.Width(name, .98f) + 10, y - 7, 32, 34, tick: false);
		// the ground they stand on
		Book.Line(new[] { new Vector2(x, y + 88), new Vector2(x + W, y + 87) }, Book.Ink, 1.8f, seed);
		for (int i = 0; i < who.Count; i++)
		{
			Book.Mob(who[i].npc, x + i * Step + 6, y + 30, 50, 57, max: 1.2f);
			string s = who[i].p + "%";
			Book.Text(s, x + i * Step + 31 - Book.Width(s, .84f) / 2, y + 92, .84f, Book.Green);
		}
	}
}

/// <summary>Thing, its name and why it is needed.</summary>
internal class Tool : Block
{
	private readonly int[] t;
	private readonly int seed, npc;
	private readonly bool right;
	private readonly List<string> name, text;
	private const float NS = .96f, TS = .86f;
	private readonly float box, lie, nl = NS * 22.5f, tl = TS * 23;
	public override IEnumerable<int> Things => t.Append(-npc);
	public Tool(Lesson q, int seed, float w)
	{
		this.seed = seed;
		W = w;
		t = q.it?.Select(GuideData.Item).Where(i => i > 0).ToArray() ?? Array.Empty<int>();
		npc = Resident.Type(q.n);
		right = seed % 3 == 1;
		box = 50 + seed % 4 * 4;
		lie = npc > 0 || t.Length == 0 ? box : Book.Wide(t[0], box, w > 230 ? 1.75f : 1.3f);
		string n = Lesson.In(q.name);
		if (n.Length == 0)
			n = string.Join(FargoGuide.T("OrJoin"), t.Take(2).Select(Lang.GetItemNameValue));
		name = Fit(n, W - lie - 10, NS);
		text = Fit(Lesson.In(q.t), W - lie - 10, TS);
		H = Math.Max(box + 6, name.Count * nl + 5 + text.Count * tl) + 5;
		Tilt = Lean(seed, .02f);
	}
	public override void Draw(float x, float y)
	{
		float ix = right ? x + W - lie : x, tx = right ? x : x + lie + 10;
		if (seed % 3 != 2)
			Book.Blot(ix - 6, y - 4, lie + 12, box + 10, seed, .32f);
		if (npc > 0)
			Book.Mob(npc, ix, y, box, box + 6, max: 1.5f);
		else
			Book.Thing(t, ix, y, lie, box, max: 2);
		Text(name, tx, y - 1, NS, nl, Book.Accent);
		Book.Under(tx, y + name.Count * nl, name.Max(q => Book.Width(q, NS)), Book.Accent, 1.5f, seed);
		for (int i = 0; i < text.Count; i++)
			Book.Text(text[i], tx + (i * 5 + seed) % 4, y + name.Count * nl + 5 + i * tl, TS, Book.Ink);
	}
}

/// <summary>Several things that one piece of advice is about, all of them beside each other.</summary>
internal class Kit : Block
{
	private readonly int[] t;
	private readonly int seed, per;
	private readonly bool beside, right;
	private readonly List<string> name, text;
	private const float NS = .96f, TS = .86f;
	private readonly float box, side, nl = NS * 22.5f, tl = TS * 23;
	private int Rows => (t.Length + per - 1) / per;
	public override IEnumerable<int> Things => t;
	public Kit(Lesson q, int seed, float w)
	{
		this.seed = seed;
		W = w;
		t = q.it.Select(GuideData.Item).Where(i => i > 0).Distinct().ToArray();
		right = seed % 3 == 1;
		// a wide note has its pictures at the side, two by two, a narrow one above the words
		beside = w > 290;
		per = beside ? Math.Min(2, t.Length) : t.Length;
		box = beside ? 44 + seed % 3 * 3 : Math.Min(46 + seed % 3 * 3, (w - (t.Length - 1) * 5) / t.Length);
		side = beside ? per * (box + 5) + 6 : 0;
		name = Fit(Lesson.In(q.name) is { Length: > 0 } n ? n : string.Join(", ", t.Take(2).Select(Lang.GetItemNameValue)), W - side, NS);
		text = Fit(Lesson.In(q.t), W - side, TS);
		float words = name.Count * nl + 5 + text.Count * tl;
		H = (beside ? Math.Max(Rows * (box + 5), words) : box + 7 + words) + 5;
		Tilt = Lean(seed, .014f);
	}
	public override void Draw(float x, float y)
	{
		float ix = beside && right ? x + W - side + 6 : x, tx = beside && !right ? x + side : x, ty = beside ? y : y + box + 7;
		if (seed % 3 != 2)
			Book.Blot(ix - 5, y - 4, per * (box + 5) + 4, Rows * (box + 5) + 4, seed, .28f);
		for (int i = 0; i < t.Length; i++)
			Book.Thing(t[i], ix + i % per * (box + 5), y + i / per * (box + 5) + (beside ? 0 : (i * 7 + seed) % 5 - 2), box, box, max: 2.5f);
		Text(name, tx, ty - 1, NS, nl, Book.Accent);
		Book.Under(tx, ty + name.Count * nl, name.Max(q => Book.Width(q, NS)), Book.Accent, 1.5f, seed);
		for (int i = 0; i < text.Count; i++)
			Book.Text(text[i], tx + (i * 5 + seed) % 4, ty + name.Count * nl + 5 + i * tl, TS, Book.Ink);
	}
}

internal static partial class Pages
{
	/// <summary>Pages of the handbook: how to prepare, not whom to fight.</summary>
	private static List<Page> Lessons(Chapter c)
	{
		New(0);
		var title = new Heading(c.Name, .74f, rng.Next(1000));
		Put(title, R(-4, 14), R(0, 5));
		sheet.Mark(0, 0, title.W + 10, title.H + 4);
		floor = title.H + 9;
		if (c.Hint.Length > 0)
			Write(c.Hint, .94f);
		var group = new List<(Func<float, Block> make, float[] widths)>();
		void Close()
		{
			while (group.Count > 0)
			{
				int i = group.FindIndex(q => Try(q.make, q.widths));
				if (i < 0)
					Place(group[i = 0].make, group[i].widths);
				group.RemoveAt(i);
			}
		}
		int number = -1;
		int first(int i)
		{
			while (i > 0 && c.page[i - 1].town != null)
				i--;
			return i;
		}
		foreach (var q in c.page)
		{
			int own = ++number;
			// towns of the plan stand two by two
			if (q.town != null)
			{
				if (own % 2 != first(own) % 2)
					continue;
				var pair = c.page.Skip(own).Take(2).Where(t => t.town != null).ToList();
				int from = note;
				note += 2;
				Close();
				Block Street(float w) => new Grid(pair.Select((t, i) => (Func<float, Block>)(_ => new Town(t, from + i))), w);
				Place(Street, 424f);
				continue;
			}
			if (q.arenas != null)
			{
				Close();
				var a = ArenaKind.Now(q.arenas);
				note += 3;
				HeadText(Lesson.In(q.h), w => new ArenaPicker(q.arenas, w), new[] { 430f });
				Place(w => new Blueprint(a.scheme, a.l, w, 446), 432f);
				Head("ArenaNeed", true, w => new ArenaNeed(a.need, w), new[] { 424f });
				continue;
			}
			bool drawn = q.scheme != null || q.income != null;
			if (q.page == 1)
				New(0);
			// a new heading or a plan closes the group of notes before it
			if ((q.h != null || drawn) && group.Count > 0)
				Close();
			int seed = note++;
			Block Make(float w)
			{
				var b = Told(w);
				b.LessonNo = own;
				return b;
			}
			Block Told(float w) => q.scheme != null ? new Blueprint(q.scheme, q.l ?? new(), w, q.h != null ? 418 : 470) : q.income != null ? new Income(q.income, w) : q.town != null ? new Town(q, seed) : q.all == 1 && q.it?.Count > 1 ? new Kit(q, seed, w) : q.it != null || q.n.ValueKind != System.Text.Json.JsonValueKind.Undefined ? new Tool(q, seed, w) : q.note == 1 ? new Note(Lesson.In(q.t), w) : new TextBlock(Lesson.In(q.t), .92f, Book.Ink, w);
			var widths = drawn ? new[] { 432f } : q.town != null ? new[] { 200f } : q.it != null || q.n.ValueKind != System.Text.Json.JsonValueKind.Undefined ? new[] { 204f, 214, 250, 300, 430 } : new[] { 206f, 250, 300, 360, 430 };
			if (q.h != null)
				HeadText(Lesson.In(q.h), Make, widths);
			else if (drawn)
				Place(Make, widths);
			// steps are read one after another
			else if (Lesson.In(q.name) is { } called && (called.StartsWith("Шаг ") || called.StartsWith("Step ")))
			{
				Close();
				floor = Math.Max(floor, last.Y);
				Place(Make, widths);
			}
			else
				group.Add((Make, widths));
		}
		Close();
		if (pages.Count % 2 == 1)
			New();
		Share(pages[^2], pages[^1]);
		return End();
	}

	private static void HeadText(string text, Func<float, Block> first, float[] widths) => Head("=" + text, false, first, widths);
}
