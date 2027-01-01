using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>One line of information with a picture of what it is about: an item or a creature.</summary>
internal class Bit
{
	public string[] t;
	public string i;
	public System.Text.Json.JsonElement n;
	public int Item => i == null ? 0 : GuideData.Item(i);
	public int Npc => n.ValueKind == System.Text.Json.JsonValueKind.Number ? n.GetInt32() : n.ValueKind == System.Text.Json.JsonValueKind.String && ModContent.TryFind(n.GetString(), out ModNPC m) ? m.Type : 0;
	public string Text => Lesson.In(t);
	/// <summary>1: about the spoils or about what comes after the victory, it has no place on the pages that prepare for the fight.</summary>
	public int a;
	/// <summary>A note about a weapon belongs to the tab of its class, everything else to the boss.</summary>
	public bool Suits(string cls) => (Item > 0 && a == 0 && ContentSamples.ItemsByType[Item] is { pick: <= 0, axe: <= 0, hammer: <= 0 } && Kinds.Of(Item) is ("melee" or "ranged" or "magic" or "summon") and var kind ? kind : null) == cls;
}

/// <summary>Fact in a free corner of the page.</summary>
internal class Fact : Block
{
	private readonly int item, npc, seed;
	private readonly List<string> text;
	private const float S = .82f, L = 18.8f;
	/// <summary>A creature has to be seen well, an item is clear at a smaller size.</summary>
	private const float Box = 48;
	/// <summary>A long weapon lies above the words, there it has room to be large.</summary>
	private readonly float wide;
	private const float High = 40;
	public override IEnumerable<int> Things => new[] { item, -npc };
	public override IEnumerable<string> Topics => Array.Empty<string>();
	public Fact(Bit q, int seed, float w)
	{
		this.seed = seed;
		W = w;
		item = q.Item;
		npc = q.Npc;
		wide = npc == 0 && Book.Wide(item, Box) > Box ? Math.Min(W * .7f, 124) : 0;
		float side = wide > 0 ? 0 : Box + 8;
		text = Fit(q.Text, W - side, S);
		// one long word may be wider than the place, the neighbours have to know it
		W = Math.Max(W, side + 2 + text.Max(l => Book.Width(l, S)));
		H = (wide > 0 ? High + 5 + text.Count * L : Math.Max(Box + 2, text.Count * L)) + 4;
		Tilt = Lean(seed, .016f);
	}
	public override void Draw(float x, float y)
	{
		if (wide > 0)
		{
			Book.Thing(item, x + seed % 3 * 8, y, wide, High);
			for (int i = 0; i < text.Count; i++)
				Book.Text(text[i], x + (i * 5 + seed) % 3, y + High + 5 + i * L, S, Book.Ink);
			return;
		}
		if (item > 0)
			Book.Thing(item, x, y, Box, Box);
		else if (npc > 0)
			Book.Mob(npc, x, y, Box, Box);
		for (int i = 0; i < text.Count; i++)
			Book.Text(text[i], x + Box + 8 + (i * 5 + seed) % 3, y + i * L, S, Book.Ink);
	}
}

/// <summary>One step of the fight: its number and what to do.</summary>
internal class Step : Block
{
	public int Number => n;
	private readonly int n, npc;
	private readonly bool only;
	private readonly List<string> text;
	private const float S = .92f, L = 21.6f;
	private float Left => npc > 0 ? 56 : only ? 36 : 32;
	private static readonly string[] eternal = { "Вечность: ", "Eternity: " };
	/// <summary>Does the step begin with the word that it is only for Eternity Mode.</summary>
	public static bool Eternal(string s) => eternal.Any(s.StartsWith);
	/// <param name="mark">0: the words stay as they are, 1: the word "Eternity" goes away, 2: a double ring at the number stands for it.</param>
	public Step(Bit q, int n, float w, int mark = 0)
	{
		string s = q.Text;
		if (mark > 0 && Eternal(s))
		{
			s = s[(s.IndexOf(' ') + 1)..];
			s = char.ToUpper(s[0]) + s[1..];
			only = mark == 2;
		}
		this.n = n;
		npc = q.Npc;
		W = w;
		text = Fit(s, W - Left, S);
		H = Math.Max(npc > 0 ? 50 : 28, text.Count * L) + 6;
		Tilt = Lean(n * 3, .012f);
	}
	public override void Draw(float x, float y)
	{
		if (npc > 0)
			Book.Mob(npc, x, y, 48, 46);
		else
		{
			string s = n.ToString();
			var c = only ? Book.Teal : Book.Accent;
			Book.Ring(x + 1, y - 2, 24, 25, c, 1.6f, n);
			if (only)
				Book.Ring(x - 3, y - 6, 32, 33, c, 1.2f, n + 5);
			Book.Text(s, x + 13 - Book.Width(s, .92f) / 2, y, .92f, c);
		}
		for (int i = 0; i < text.Count; i++)
			Book.Text(text[i], x + Left + (i * 5 + n) % 3, y + i * L, S, Book.Ink);
	}
}

/// <summary>Numbers of a boss in this world: difficulty and Eternity Mode are already counted, because the game itself is asked.</summary>
internal class Numbers : Block
{
	private static readonly int[] burns = { BuffID.Poisoned, BuffID.OnFire, BuffID.OnFire3, BuffID.Frostburn2, BuffID.CursedInferno, BuffID.Ichor, BuffID.ShadowFlame, BuffID.Venom, BuffID.BetsysCurse, BuffID.Daybreak };
	private readonly int npc;
	private readonly List<(string k, string v)> rows = new();
	private readonly List<string> works, fails;
	private const float S = .88f, L = 21, TS = .80f, TL = 18.6f;
	public Numbers(int npc, float w)
	{
		this.npc = npc;
		W = w;
		var n = new NPC();
		n.SetDefaults(npc);
		if (npc is not (NPCID.EaterofWorldsHead or NPCID.MoonLordCore))
			rows.Add((FargoGuide.T("Life"), n.lifeMax.ToString("N0", FargoGuide.Russian ? new System.Globalization.CultureInfo("ru-RU") : System.Globalization.CultureInfo.InvariantCulture)));
		// the Moon Lord is told part by part
		if (npc != NPCID.MoonLordCore)
			rows.Add((FargoGuide.T("Armor"), n.defense.ToString()));
		if (n.damage > 0)
			rows.Add((FargoGuide.T("Touch"), n.damage.ToString()));
		// in the middle of a sentence the Russian names of the game begin with a small letter
		static string Name(int b) => Lang.GetBuffName(b).TrimEnd('!') is var s && !FargoGuide.Russian ? s : b == BuffID.OnFire ? "огонь" : char.ToLower(s[0]) + s[1..];
		string List(bool immune) => string.Join(", ", burns.Where(b => n.buffImmune[b] == immune).Select(Name).Distinct());
		int immune = burns.Count(b => n.buffImmune[b]);
		works = Fit(immune == 0 ? FargoGuide.T(n.buffImmune[BuffID.Frostburn] ? "A2NoFrost" : "A2AllWork") : immune < burns.Length ? FargoGuide.T("Works", List(false)) : "", W, TS);
		fails = Fit(immune == burns.Length ? FargoGuide.T("A2NoneWork") : immune > 0 ? FargoGuide.T("Fails", List(true)) : "", W, TS);
		H = 26 + rows.Count * L + (works.Count + fails.Count) * TL + 10;
		Tilt = Lean(npc, .012f);
	}
	public override void Draw(float x, float y)
	{
		string name = Progress.ChapterOf(npc) is { } ch && npc != NPCID.Retinazer && npc != NPCID.Spazmatism ? GuideData.Chapters.Find(c => c.k == ch).Name : Lang.GetNPCNameValue(npc);
		Book.Text(name, x, y - 1, .98f, Book.Accent);
		Book.Under(x, y + 21, Book.Width(name, .98f), Book.Accent, 1.5f, npc);
		float ty = y + 26;
		foreach (var (k, v) in rows)
		{
			Book.Text(k, x, ty, S, Book.Ink);
			Book.Text(v, x + 118, ty, S, Book.Red);
			ty += L;
		}
		Text(works, x, ty + 2, TS, TL, Book.Green);
		Text(fails, x, ty + 4 + works.Count * TL, TS, TL, Book.Faded);
	}
}

/// <summary>Creature of these places with its numbers and what it drops.</summary>
internal class Creature : Block
{
	private readonly int npc, seed;
	private readonly string name;
	private readonly List<string> text;
	private const float Box = 58, S = .80f, L = 18.4f;
	public override IEnumerable<int> Things => new[] { -npc };
	public Creature(int npc, int seed, float w)
	{
		this.npc = npc;
		this.seed = seed;
		W = w;
		name = Lang.GetNPCNameValue(npc);
		var n = new NPC();
		n.SetDefaults(npc);
		string s = FargoGuide.T("MobNumbers", n.lifeMax, n.defense, n.damage);
		// what is needed for something goes before the rest
		var l = Progress.Loot(npc).Where(d => !ItemID.Sets.BossBag[d.Type] && ContentSamples.ItemsByType[d.Type] is var i && !i.vanity && i.bait == 0).OrderByDescending(d => GuideData.UsedIn(d.Type).Count > 0).ThenBy(d => d.Rate).Take(2).ToList();
		if (l.Count > 0)
			s += " " + FargoGuide.T("Drops", string.Join(", ", l.Select(d => Lang.GetItemNameValue(d.Type) + " " + Pages.Pct(d.Rate))));
		text = Fit(s, W - Box - 10, S);
		H = Math.Max(Box, 24 + text.Count * L) + 4;
		Tilt = Lean(seed, .014f);
	}
	public override void Draw(float x, float y)
	{
		Book.Mob(npc, x, y, Box, Box, flip: seed % 2 == 0);
		float s = Math.Min(.92f, .92f * (W - Box - 10) / Math.Max(1, Book.Width(name, .92f)));
		bool on = Book.In(x + Box + 10, y - 2, Book.Width(name, s), 22);
		Book.Text(name, x + Box + 10, y - 1, s, on ? Book.Red : Book.Accent);
		Book.Under(x + Box + 10, y + 19, Book.Width(name, s), on ? Book.Red : Book.Accent, 1.4f, seed);
		if (on)
			Book.Lead(-npc, name);
		Text(text, x + Box + 10, y + 24, S, L, Book.Ink);
	}
}

/// <summary>Drawing together with what it shows: the words never part from the picture.</summary>
internal class Sketch : Block
{
	private readonly string name;
	private readonly List<string> text;
	private readonly Vector2 size;
	private readonly Book.Pose pose;
	private readonly bool ink;
	private const float S = .80f, L = 18.4f;
	/// <param name="rough">How many traces of work stay around the drawing.</param>
	public Sketch(string name, float w, float h, int seed = 1, float rough = 1, float turn = 0)
	{
		this.name = name;
		ink = Book.Inked(name) != null;
		string t = Art.Note(name) ?? "";
		size = Art.Fit(name, w, h);
		// the picture of a plain thing needs no words
		if (t.Length == 0)
		{
			// a drawing that lies askew takes more place than a straight one
			if (!ink)
				turn = 0;
			float c = Math.Abs(MathF.Cos(turn)), s = Math.Abs(MathF.Sin(turn)), k = Math.Min(1, Math.Min(w / (size.X * c + size.Y * s), h / (size.X * s + size.Y * c)));
			size *= k;
			(W, H) = (size.X * c + size.Y * s, size.X * s + size.Y * c);
			text = new();
			pose = new Book.Pose(name, size.X, size.Y, seed % 2 == 0, seed, rough, 1.25f, turn);
			return;
		}
		W = Math.Max(size.X, Math.Min(w, 128));
		text = Fit(t, W, S);
		// a tall text takes its place from the drawing, not from the neighbours
		if (size.Y + text.Count * L + 5 > h)
		{
			size = Art.Fit(name, w, Math.Max(40, h - text.Count * L - 5));
			W = Math.Max(size.X, Math.Min(w, 128));
			text = Fit(t, W, S);
		}
		H = size.Y + text.Count * L + 5;
		pose = new Book.Pose(name, size.X, size.Y, seed % 2 == 0, seed, rough);
	}
	public override void Soon()
	{
		if (ink)
			Book.SketchedSoon(pose);
		else
			Book.SoftSoon(name);
	}
	public float Picture => Math.Min(size.X, size.Y);
	public float Area => size.X * size.Y;
	/// <summary>Things on this page that the drawing shows.</summary>
	public HashSet<int> Topic;
	/// <summary>Only for the look of the page: it steps back behind drawings of the thing itself.</summary>
	public bool Pale;
	public override void Draw(float x, float y)
	{
		if (ink)
			Book.Sketched(pose, x, y, Book.Nib * (Pale ? .74f : 1));
		else
			Book.Soft(name, x + (W - size.X) / 2, y, size.X, size.Y, Color.White * .94f);
		for (int i = 0; i < text.Count; i++)
			Book.Text(text[i], x + (W - Book.Width(text[i], S)) / 2, y + size.Y + 4 + i * L, S, Color.Lerp(Book.Ink, Book.Faded, .35f));
	}
}

