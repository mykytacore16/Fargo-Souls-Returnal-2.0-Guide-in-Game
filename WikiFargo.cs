using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>
/// A sentence or two with a sign at the left: the thing it is about, a small mark of the mod or a key of the keyboard.
/// Pictures of things may also stand between the words, as the game itself writes it.
/// </summary>
internal class Phrase : Block
{
	private readonly int[] lead;
	private readonly string symbol, key;
	private readonly int page, seed;
	private readonly List<string> title;
	private readonly List<(float x, float y, int item, string s)> bits = new();
	private readonly float left, top, box, s = .86f;
	private readonly Color ink;
	private const float TS = .92f, TL = 21.6f, Icon = 22;
	private float L => s * 23;

	public Phrase(string text, int seed, float w, int[] lead = null, string symbol = null, string key = null, string title = null, int page = 0, float scale = .86f, Color? ink = null)
		: this(Fargo.Split(text ?? ""), seed, w, lead, symbol, key, title, page, scale, ink) { }

	/// <param name="page">Where a click on the title leads.</param>
	public Phrase(List<(int item, string text)> text, int seed, float w, int[] lead = null, string symbol = null, string key = null, string title = null, int page = 0, float scale = .86f, Color? ink = null)
	{
		this.seed = seed;
		this.lead = lead ?? Array.Empty<int>();
		this.symbol = symbol;
		this.key = key;
		this.page = page;
		this.ink = ink ?? Book.Ink;
		s = scale;
		box = this.lead.Length > 1 ? 34 : this.lead.Length == 1 ? 40 : key != null ? Math.Max(30, Book.Width(key, .92f) + 14) : symbol != null ? 32 : 0;
		left = box > 0 ? box + 9 : 0;
		this.title = Fit(title, w - left, TS);
		top = this.title.Count > 0 ? this.title.Count * TL + 3 : 0;
		// one long word makes all the letters a little smaller, nothing is cut off
		while (!Weave(text, w - left) && s > .80f)
			s -= .02f;
		int lines = bits.Count == 0 ? 0 : (int)MathF.Round((bits[^1].y - top) / L) + 1;
		W = left + Math.Max(this.title.Count == 0 ? 0 : this.title.Max(q => Book.Width(q, TS)), bits.Count == 0 ? 0 : bits.Max(b => b.x + (b.item > 0 ? Icon : Book.Width(b.s, s)))) + 4;
		H = Math.Max(this.lead.Length > 1 ? this.lead.Length * 35 : box > 0 ? Math.Min(box, 40) : 0, top + lines * L) + 5;
		Tilt = Lean(seed, .010f);
	}

	/// <summary>Lays the words and the pictures in lines. A picture never parts from the word after it.</summary>
	private bool Weave(List<(int item, string text)> text, float w)
	{
		bits.Clear();
		bool fits = true;
		float x = 0, y = top, space = Book.Width(" ", s);
		string line = "";
		float from = 0;
		void Flush()
		{
			if (line.Length > 0)
				bits.Add((from, y, 0, line));
			line = "";
		}
		int waiting = 0;
		foreach (var (item, words) in text)
		{
			if (item > 0)
			{
				// two pictures side by side: the first one is put down by itself
				if (waiting > 0)
				{
					Flush();
					if (x + Icon * 2 > w)
						(x, y) = (0, y + L);
					bits.Add((x, y, waiting, null));
					x += Icon + 3;
				}
				waiting = item;
				continue;
			}
			foreach (string word in words.Split(' ', StringSplitOptions.RemoveEmptyEntries))
			{
				float ww = Book.Width(word, s), need = ww + (waiting > 0 ? Icon + 3 : 0);
				fits &= need <= w + 1;
				if (x > 0 && x + space + need > w)
				{
					Flush();
					(x, y) = (0, y + L);
				}
				if (waiting > 0)
				{
					Flush();
					if (x > 0)
						x += space;
					bits.Add((x, y, waiting, null));
					x += Icon + 3;
					waiting = 0;
				}
				if (line.Length == 0)
					from = bits.Count > 0 && bits[^1].item > 0 && bits[^1].y == y ? x : x > 0 ? x + space : 0;
				line = line.Length == 0 ? word : line + " " + word;
				x = from + Book.Width(line, s);
			}
		}
		Flush();
		return fits;
	}

	public override IEnumerable<int> Things => lead.Concat(bits.Where(b => b.item > 0).Select(b => b.item));

	public override void Draw(float x, float y)
	{
		for (int i = 0; i < lead.Length; i++)
		{
			if (lead.Length == 1 && seed % 2 == 0)
				Book.Blot(x - 4, y - 3, box + 8, box + 8, seed, .24f);
			Book.Thing(lead[i], x, y + i * 35, box, box, tick: lead.Length == 1);
		}
		if (symbol != null && Fargo.Symbol(symbol) is { } t)
			Book.Pixels(t, null, x + box / 2, y + box / 2 + 1, box, box, 1.5f);
		if (key != null)
			Cap(key, x, y, box, seed);
		float tx = x + left;
		bool on = page != 0 && title.Count > 0 && Book.In(tx, y - 2, title.Max(q => Book.Width(q, TS)), title.Count * TL + 2);
		for (int i = 0; i < title.Count; i++)
		{
			Book.Text(title[i], tx, y - 1 + i * TL, TS, on ? Book.Red : Book.Accent);
			if (page != 0)
				Book.Under(tx, y + (i + 1) * TL - 3, Book.Width(title[i], TS), on ? Book.Red : Book.Accent * .6f, on ? 1.9f : 1.1f, seed + i);
		}
		if (on)
			Book.Lead(page);
		// a lone line stands in the middle of its sign
		float down = title.Count == 0 && box > 0 && bits.Count > 0 && bits[^1].y == top ? Math.Max(0, (Math.Min(box, 40) - L) / 2) : 0;
		foreach (var (bx, by, item, words) in bits)
			if (item > 0)
				Book.Thing(item, tx + bx, y + down + by - 2, Icon, Icon, tick: false);
			else
				Book.Text(words, tx + bx, y + down + by, s, ink);
	}

	/// <summary>Key of the keyboard, drawn with the pen.</summary>
	private static void Cap(string key, float x, float y, float w, int seed)
	{
		Book.Blot(x - 3, y - 2, w + 6, 34, seed, .30f);
		Book.Frame(x, y, w, 28, Book.Ink * .85f, 1.6f, seed);
		Book.Line(new[] { new Vector2(x + 3, y + 31), new Vector2(x + w - 2, y + 31.5f) }, Book.Ink * .55f, 1.6f, seed, .4f);
		Book.Text(key, x + (w - Book.Width(key, .92f)) / 2, y + 4, .92f, Book.Accent);
	}
}

/// <summary>What has become better, worse or just different: an arrow up, an arrow down or a wave before every line.</summary>
internal class Shifts : Block
{
	private readonly List<(int dir, List<string> t)> l;
	private readonly int seed;
	private const float S = .88f, L = 20.6f, Left = 24, Box = 36;
	public Shifts(IEnumerable<(int dir, string text)> all, int seed, float w)
	{
		this.seed = seed;
		l = all.Select(q => (q.dir, Fit(q.text, w - Left - Box, S))).ToList();
		W = Box + Left + l.Max(q => q.t.Max(z => Book.Width(z, S))) + 4;
		H = Math.Max(40, l.Sum(q => q.t.Count * L + 6) - 2);
		Tilt = Lean(seed, .010f);
	}
	public override void Draw(float x, float y)
	{
		if (Fargo.Symbol("EModeIcon") is { } t)
			Book.Pixels(t, null, x + 14, y + 18, 30, 36, 1.5f);
		if (l.Count == 1 && l[0].t.Count == 1)
			y += 8;
		x += Box;
		for (int i = 0; i < l.Count; i++)
		{
			var (dir, text) = l[i];
			var c = dir > 0 ? Book.Green : dir < 0 ? Book.Red : Book.Accent;
			if (dir == 0)
				Book.Line(Enumerable.Range(0, 7).Select(k => new Vector2(x + 2 + k * 2.4f, y + 10 + 3 * MathF.Sin(k * 1.1f))).ToList(), c, 1.9f, seed + i, .3f);
			else
			{
				float tip = dir > 0 ? y + 2 : y + 17, end = dir > 0 ? y + 17 : y + 2, back = tip + dir * 6;
				Book.Line(new[] { new Vector2(x + 9, end), new Vector2(x + 9.5f, tip) }, c, 2, seed + i, .4f);
				Book.Line(new[] { new Vector2(x + 4, back), new Vector2(x + 9.5f, tip), new Vector2(x + 14.5f, back) }, c, 2, seed + i + 1, .4f);
			}
			Text(text, x + Left, y, S, L, Book.Ink);
			y += text.Count * L + 6;
		}
	}
}

/// <summary>A number in a ring with a word about it.</summary>
internal class Ringed : Block
{
	private readonly string n;
	private readonly List<string> text;
	private readonly int seed;
	private readonly float nw;
	private const float NS = 1.16f, S = .86f, L = 19.8f;
	public Ringed(string n, string text, int seed, float w)
	{
		this.n = n;
		this.seed = seed;
		nw = Book.Width(n, NS) + 20;
		this.text = Fit(text, w - nw - 12, S);
		W = nw + 12 + this.text.Max(q => Book.Width(q, S)) + 3;
		H = Math.Max(33, this.text.Count * L) + 4;
		Tilt = Lean(seed, .010f);
	}
	public override void Draw(float x, float y)
	{
		Book.Text(n, x + 10, y + 5, NS, Book.Accent);
		Book.Ring(x + 1, y + 1, nw - 2, 29, Book.Accent, 1.7f, seed);
		Text(text, x + nw + 12, y + Math.Max(0, (32 - text.Count * L) / 2), S, L, Book.Ink);
	}
}

/// <summary>Two treasure bags, an arrow and the thing they are traded for.</summary>
internal class Trade : Block
{
	private readonly int bag, n, item, seed;
	private readonly List<string> text;
	private const float S = .84f, L = 19.4f;
	public Trade(int bag, int n, int item, string text, int seed, float w)
	{
		(this.bag, this.n, this.item, this.seed) = (bag, n, item, seed);
		W = w;
		this.text = Fit(text, w, S);
		H = 58 + this.text.Count * L + 3;
		Tilt = Lean(seed, .012f);
	}
	public override IEnumerable<int> Things => new[] { bag };
	public override void Draw(float x, float y)
	{
		float left = x + Math.Max(0, (W - 172) / 2);
		Book.Blot(left - 5, y - 3, 60, 58, seed, .28f);
		Book.Thing(bag, left, y, 50, 50, n);
		Book.Arrow(left + 60, y + 27, left + 108, y + 26, seed % 2 == 0 ? .25f : -.25f, Book.Accent, 2, seed);
		Book.Thing(item, left + 118, y, 50, 50);
		Text(text, x, y + 58, S, L, Book.Ink);
	}
}

/// <summary>An energized boss: how strong it is and what it leaves for one, five and ten summons.</summary>
internal class Swarmed : Block
{
	private readonly Fargo.Energized e;
	private readonly int item, seed;
	private const float S = .90f, Row = 25, Head = 58, Label = 118;
	private readonly List<(string label, int icon, string[] v)> rows = new();
	public Swarmed(Fargo.Energized e, int item, int seed, float w)
	{
		(this.e, this.item, this.seed) = (e, item, seed);
		W = w;
		var f = FargoGuide.Russian ? new System.Globalization.CultureInfo("ru-RU") : System.Globalization.CultureInfo.InvariantCulture;
		rows.Add((FargoGuide.T("Life"), 0, e.Rows.Select(q => q.life.ToString("N0", f)).ToArray()));
		rows.Add((FargoGuide.T("Touch"), 0, e.Rows.Select(q => q.damage.ToString("N0", f)).ToArray()));
		// what is not given yet leaves an empty place
		if (e.Bag > 0)
			rows.Add((null, e.Bag, e.Rows.Select(q => "×" + e.Bags(q.n)).ToArray()));
		if (e.Trophy > 0)
			rows.Add((null, e.Trophy, e.Rows.Select(q => q.n < 3 ? "" : "×" + q.n / 3).ToArray()));
		if (e.Prize > 0)
			rows.Add((null, e.Prize, e.Rows.Select(q => q.n < 10 ? "" : "×" + q.n / 10).ToArray()));
		H = Head + rows.Sum(r => r.icon > 0 ? 36 : Row) + 4;
	}
	public override IEnumerable<int> Things => new[] { -e.Npc, item }.Concat(rows.Where(r => r.icon > 0).Select(r => r.icon));
	public override void Draw(float x, float y)
	{
		float step = (W - Label) / e.Rows.Count;
		Book.Mob(e.Npc, x + 14, y - 4, 74, 58);
		for (int i = 0; i < e.Rows.Count; i++)
		{
			string n = "×" + e.Rows[i].n;
			Book.Thing(item, x + Label + i * step + step / 2 - 18, y - 6, 36, 36, tick: false);
			Book.Text(n, x + Label + i * step + (step - Book.Width(n, S)) / 2, y + 31, S, Book.Ink);
		}
		Book.Line(new[] { new Vector2(x + 2, y + Head - 5), new Vector2(x + W / 2, y + Head - 4), new Vector2(x + W - 2, y + Head - 5.5f) }, Book.Ink * .7f, 1.5f, seed);
		float ty = y + Head;
		foreach (var (label, icon, v) in rows)
		{
			float h = icon > 0 ? 36 : Row;
			if (icon > 0)
				Book.Thing(icon, x + 34, ty + 1, 34, 34);
			else
				Book.Text(label, x + 2, ty + 2, Math.Min(S, S * (Label - 8) / Math.Max(1, Book.Width(label, S))), Book.Ink);
			for (int i = 0; i < v.Length; i++)
			{
				float s = Math.Min(S, S * (step - 6) / Math.Max(1, Book.Width(v[i], S)));
				Book.Text(v[i], x + Label + i * step + (step - Book.Width(v[i], s)) / 2, ty + (h - 21) / 2, s, icon > 0 ? Book.Accent : Book.Red);
			}
			ty += h;
		}
	}
}

/// <summary>Ten summons, the boss and what it leaves only then.</summary>
internal class TenAtOnce : Block
{
	private readonly int summon, npc, prize;
	private readonly List<string> text;
	private const float S = .86f, L = 19.8f;
	public TenAtOnce(int summon, int npc, int prize, float w)
	{
		(this.summon, this.npc, this.prize) = (summon, npc, prize);
		W = w;
		text = Fit(FargoGuide.T(npc == NPCID.DungeonGuardian ? "FargoTenDay" : "FargoTen", Lang.GetItemNameValue(summon)), w, S);
		H = 70 + text.Count * L + 3;
	}
	public override IEnumerable<int> Things => new[] { summon, -npc };
	public override void Draw(float x, float y)
	{
		float step = (W - 50) / 2;
		Book.Thing(summon, x, y + 8, 50, 50, 10);
		Book.Arrow(x + 56, y + 34, x + step - 14, y + 33, .25f, Book.Accent, 2, 1);
		Book.Mob(npc, x + step - 8, y, 66, 64);
		Book.Arrow(x + step + 64, y + 33, x + 2 * step - 6, y + 34, -.25f, Book.Accent, 2, 2);
		Book.Thing(prize, x + 2 * step, y + 8, 50, 50);
		Text(text, x, y + 70, S, L, Book.Ink);
	}
}

internal static partial class Pages
{
	/// <summary>Remarks written by hand that already stand in one of the blocks of this file: the list of remarks leaves them out.</summary>
	private static readonly HashSet<string[]> taken = new();

	/// <summary>Remarks of this thing on the given subject, in the language of the book. From now on they belong to the block that asked.</summary>
	private static List<string> Take(int type, string about)
	{
		var l = (About.Of(type)?.n ?? Array.Empty<string[]>()).Where(q => Regex.IsMatch(q[0], about)).ToList();
		taken.UnionWith(l);
		return l.Select(Lesson.In).ToList();
	}
	private static string Quoted(string s) => FargoGuide.Russian ? "«" + s + "»" : "\"" + s + "\"";
	private static bool Knows(int type, string about) => About.Of(type)?.a is { } a && Regex.IsMatch(a[0], about);

	static partial void ItemFargo(int type)
	{
		taken.Clear();
		FargoShares(type, "FargoParts");
		FargoUpgrade(type);
		FargoPower(type);
		FargoEternity(type);
		FargoSwarm(type);
		FargoTrades(type);
		FargoPerks(type);
	}

	/// <summary>What every part of a Force or a Soul does.</summary>
	private static void FargoShares(int type, string head)
	{
		var l = Fargo.Shares(type);
		if (l.Count < 2)
			return;
		var rows = l.Select(q =>
		{
			int seed = note++;
			return (Func<float, Block>)(w => new Phrase(q.Text, seed, w, q.Who, scale: q.Title ? .88f : .86f, ink: q.Title ? Book.Teal : null));
		}).ToList();
		// short sentences stand side by side, long ones take the whole width: a narrow column of them is hard to read
		bool wide = l.Count(q => q.Mixed) > 1 || l.Average(q => q.Text.Sum(t => t.text?.Length ?? 6)) > 105;
		Block Set(int n, float w) => wide ? new Pile(rows.Take(n).Select(q => q(w)), 8) : new Grid(rows.Take(n), w);
		while (rows.Count > 0)
		{
			int most = rows.Count;
			while (most > 1 && Set(most, 428).H > 400)
				most--;
			// nobody stays alone at the end, and two pages share the sentences fairly
			if (rows.Count > most && rows.Count <= most * 2)
				most = Math.Max((rows.Count + 1) / 2, 1);
			var part = Set(most, 428);
			if (head != null)
				Head(head, _ => part, 428);
			// the rest goes on after the beginning, never before it
			else if (!Try(_ => part, new[] { 428f }))
			{
				New(0);
				Try(_ => part, new[] { 428f });
			}
			head = null;
			rows.RemoveRange(0, most);
		}
	}

	/// <summary>An enchantment under the Wizard Enchantment and inside its Force.</summary>
	private static void FargoUpgrade(int type)
	{
		var l = new List<Func<float, Block>>();
		int wizard = GuideData.Item("FargowiltasSouls/WizardEnchant"), force = Fargo.ForceOf(type);
		if (Fargo.Wizard(type) is { } better && type != wizard)
		{
			// a remark that only repeats it goes away, one with a number of its own stays
			if (!(ItemLoader.GetItem(type).Name is "ShadewoodEnchant" or "TinEnchant" or "CactusEnchant" or "CrimsonEnchant" or "ShadowEnchant" or "CrystalAssassinEnchant"))
				Take(type, "^С Зачарованием колдуна в слоте выше");
			int seed = note++;
			l.Add(w => new Phrase(better, seed, w, new[] { wizard }, title: FargoGuide.T("FargoWizard")));
		}
		if (force > 0)
		{
			int seed = note++;
			var inside = Fargo.Shares(force).Where(q => q.Who.Contains(type)).SelectMany(q => q.Text).ToList();
			if (inside.Count > 0)
				l.Add(w => new Phrase(inside, seed, w, new[] { force }, title: FargoGuide.T("FargoInside", Lang.GetItemNameValue(force)), page: force));
		}
		if (l.Count > 0)
			Head("FargoUpgrade", w => new Pile(l.Select(q => q(w)), 9), 214, 240, 280, 330, 424);
	}

	/// <summary>Damage of the effect of an accessory, its active skills and what can be switched off.</summary>
	private static void FargoPower(int type)
	{
		var l = new List<Func<float, Block>>();
		if (Fargo.Damage(type) is { } d)
		{
			int seed = note++;
			string how = d.cls != null ? FargoGuide.T("FargoOf_" + d.cls) : null;
			l.Add(w => new Ringed(d.share ? d.damage + "%" : d.damage.ToString(), FargoGuide.T(d.share ? "FargoShare" : how != null ? "FargoDamage" : "FargoDamageFlat", how), seed, w));
		}
		var skills = Fargo.Skills(type);
		if (skills.Count is 1 or 2)
		{
			Take(type, @"^Назначьте клавишу активного умения(, (без|иначе)[^.]*)?\.( Перезарядка \d+ секунд(, метка держится 6)?\.)?$");
			foreach (var (name, text, key) in skills)
			{
				int seed = note++;
				// what the skill does is already told in the first words of the article
				string what = Knows(type, "^Даёт умение") && text.Length < 90 ? "" : text + " ";
				string bind = key != null ? "" : (Fargo.SkillMenu is { } menu ? FargoGuide.T("FargoBind", menu) : FargoGuide.T("FargoBindAny"));
				l.Add(w => new Phrase((what + bind).Trim(), seed, w, key: key ?? "?", title: FargoGuide.T("FargoSkill", name)));
			}
		}
		else if (skills.Count > 2)
		{
			int seed = note++;
			string all = FargoGuide.T("FargoSkills", skills.Count, string.Join(", ", skills.Select(q => Quoted(q.name)))) + " " + (Fargo.SkillMenu is { } menu ? FargoGuide.T("FargoBinds", menu) : FargoGuide.T("FargoBindsAny"));
			l.Add(w => new Phrase(all, seed, w, key: Fargo.SkillMenu ?? "?"));
		}
		var switches = Fargo.Switches(type);
		if (switches.Count > 0)
		{
			Take(type, "выключить в меню эффектов|выключаются в меню|включите его в меню эффектов");
			int seed = note++;
			string List(bool on) => string.Join(", ", switches.Where(q => q.on == on).Select(q => Quoted(q.name)));
			string where = Fargo.SwitchMenu is { } m ? FargoGuide.T("FargoMenu", m) : FargoGuide.T("FargoMenuAny");
			string text = string.Join(" ", new[] { List(true) is { Length: > 0 } a ? FargoGuide.T("FargoSwitch", where, a) : "", List(false) is { Length: > 0 } b ? FargoGuide.T("FargoSwitchOff", where, b) : "" }.Where(q => q.Length > 0));
			l.Add(w => new Phrase(text, seed, w, symbol: "SoulToggler"));
		}
		if (l.Count == 0)
			return;
		Head("FargoPower", w => new Pile(l.Select(q => q(w)), 9), l.Count < 3 && skills.All(q => q.text.Length < 150) ? new[] { 214f, 240, 280, 330, 424 } : new[] { 280f, 330, 380, 424 });
	}

	/// <summary>Kind of a change, so that a remark written by hand takes the place of the dry words of the mod.</summary>
	private static string Rule(string s) => Regex.IsMatch(s, "урон на \\d|^Damage") ? "Damage" : Regex.IsMatch(s, "скорость атаки на \\d|работают на \\d|^Speed") ? "Speed" : Regex.IsMatch(s, "крупнее|^Scale") ? "Scale"
		: Regex.IsMatch(s, "бьёт дугой|^SwordRework") ? "Sword" : Regex.IsMatch(s, "укол |^SpearRework") ? "Spear" : Regex.IsMatch(s, "хлыст|^WhipStack") ? "Whip" : "";

	/// <summary>What Eternity Mode changes in this thing.</summary>
	private static void FargoEternity(int type)
	{
		var mod = Fargo.Changes(type);
		var hand = (About.Of(type)?.n ?? Array.Empty<string[]>()).Where(q => q[0].StartsWith("В режиме Вечность")).ToList();
		taken.UnionWith(hand);
		var l = new List<(int dir, string text)>();
		foreach (var q in hand)
		{
			// the title already says when
			string rule = Rule(q[0]), text = Regex.Replace(Lesson.In(q), "^(В режиме Вечность|In Eternity Mode),? ", "");
			var same = mod.Where(m => Rule(m.rule) == rule).ToList();
			l.Add((same.Count > 0 ? same[0].dir : Regex.IsMatch(q[0], "ослаблен|слабее|ниже|только после") ? -1 : 1, char.ToUpper(text[0]) + text[1..]));
		}
		foreach (var (dir, rule, text) in mod.Where(m => hand.All(h => Rule(h[0]) != Rule(m.rule))))
			l.Add((dir, rule switch { "SwordRework" => FargoGuide.T("FargoSword"), "SpearRework" => FargoGuide.T("FargoSpear"), "MythrilHalberdRework" => FargoGuide.T("FargoMythril"), _ => text }));
		if (l.Count == 0)
			return;
		int seed = note++;
		Head("InEternity", w => new Shifts(l, seed, w), 206, 230, 262, 300, 340, 424);
	}

	/// <summary>Numbers of an energized boss, or how to earn an energizer.</summary>
	private static void FargoSwarm(int type)
	{
		if (Fargo.Swarm(type) is { } e)
		{
			int seed = note++;
			Head("FargoEnergized", w => new Swarmed(e, type, seed, w), 330, 380, 420);
		}
		if (Fargo.Prize(type) is { summon: > 0 } p)
			Head("FargoReward", w => new TenAtOnce(p.summon, p.npc, type, w), 250, 290, 330);
	}

	/// <summary>Treasure bags are traded for any of the things they may hold.</summary>
	private static void FargoTrades(int type)
	{
		foreach (var r in Fargo.ForBags(type).DistinctBy(r => r.requiredItem[0].type).Take(2))
		{
			int seed = note++;
			string text = FargoGuide.T("FargoTrade", Station(r.requiredTile.FirstOrDefault(TileID.Solidifier)));
			Head("FargoTradeHead", w => new Trade(r.requiredItem[0].type, r.requiredItem[0].stack, type, text, seed, w), 206, 230, 262);
		}
		var all = Fargo.OfBag(type);
		if (all.Count == 0)
			return;
		string how = FargoGuide.T("FargoTradeAny", all[0].requiredItem[0].stack, Station(all[0].requiredTile.FirstOrDefault(TileID.Solidifier)));
		Head("FargoTradeHead", w => new Pile(new Block[] { new TextBlock(how, .88f, Book.Ink, w), new Scatter(all.Select(r => (new[] { r.createItem.type }, (string)null)), 46, w) }, 3), all.Count > 5 ? new[] { 276f, 330 } : new[] { 222f, 250, 300 });
	}

	/// <summary>What Mutant's Mod adds to an ordinary thing: small conveniences, each with the mark the mod itself uses.</summary>
	private static void FargoPerks(int type)
	{
		var l = new List<(string symbol, string text)>();
		var i = ContentSamples.ItemsByType[type];
		if (Fargo.Endless(type) is > 0 and var many)
		{
			Take(type, @"^Соберите \d+ штук");
			if (!(About.Of(type)?.n ?? Array.Empty<string[]>()).Any(q => q[0].Contains("действуют без конца")))
				l.Add(("InfinitePotions", FargoGuide.T("FargoEndless", many)));
		}
		if (Fargo.FullStack(type))
		{
			Take(type, "^В хардмоде стопка из 3996");
			l.Add(("Infinity", FargoGuide.T("FargoStack")));
		}
		if (Fargo.Station(type) is > 0 and var buff)
		{
			Take(type, "эффект включается сам");
			l.Add(("PermanentStationsNearby", FargoGuide.T("FargoStation", Lang.GetBuffName(buff))));
		}
		if (Fargo.FromBank(type))
			l.Add(("WorksInPiggy", FargoGuide.T("FargoBank")));
		string fountain = type switch { ItemID.PureWaterFountain => "Ocean", ItemID.DesertWaterFountain or ItemID.OasisFountain => "Desert", ItemID.JungleWaterFountain => "Jungle", ItemID.IcyWaterFountain => "Snow", ItemID.CorruptWaterFountain => "Corruption", ItemID.CrimsonWaterFountain => "Crimson", ItemID.HallowedWaterFountain => "Hallow", _ => null };
		if (fountain != null && Fargo.Fountains && !Knows(type, "фонтаном считается"))
			l.Add(("FountainEffect", FargoGuide.T("FargoFountain_" + fountain)));
		if (Fargo.Townsfolk && type is ItemID.BugNet or ItemID.GoldenBugNet or ItemID.FireproofBugNet)
		{
			Take(type, "поймать и жителя");
			l.Add(("CatchNPCs", FargoGuide.T("FargoNet")));
		}
		if (Fargo.Lures && type is ItemID.MechanicsRod or ItemID.SittingDucksFishingRod or ItemID.HotlineFishingHook or ItemID.GoldenFishingRod && !Knows(type, "поплавк"))
			l.Add(("ExtraLures", FargoGuide.T("FargoLures", type == ItemID.GoldenFishingRod ? 3 : 2)));
		if (Fargo.TorchGod && type == ItemID.TorchGodsFavor)
			l.Add(("AbidesTrueTorchLuck", FargoGuide.T("FargoTorch")));
		if (i.createTile >= 0 && TileID.Sets.CanBeSleptIn[i.createTile] && Fargo.BedSpeed is > 1 and var fast)
			l.Add(("BedSpeed", FargoGuide.T("FargoBed", fast)));
		if (Fargo.Hour(type) is not 0 and var hour && !Knows(type, "сразу наступит"))
			l.Add(("SpawnRate", FargoGuide.T(hour > 0 ? "FargoNight" : "FargoDay")));
		var gifts = Fargo.Gifts(type);
		if (gifts.Count > 0)
			l.Add(("TreeTreasure", FargoGuide.T(gifts[0].sure ? "FargoWood" : "FargoGift", string.Join(", ", gifts.Select(q => q.place.ToLower() + " (" + Coins(q.price) + ")")), gifts[0].stack)));
		if (Fargo.Copied(type) && i.value > 0)
			l.Add(("DuplicatableAtTree", FargoGuide.T(Fargo.PartsCopied(type) ? "FargoCopyParts" : "FargoCopy", Coins(i.value * 2))));
		if (l.Count == 0)
			return;
		int seed = note;
		note += l.Count;
		Head("FargoMutant", w => new Pile(l.Select((q, n) => (Block)new Phrase(q.text, seed + n, w, symbol: q.symbol)), 8), 206, 236, 270, 320, 424);
	}
}
