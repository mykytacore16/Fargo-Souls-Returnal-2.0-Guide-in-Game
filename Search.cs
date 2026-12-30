using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>Search field above the left page: a name in Russian or in English opens its page.</summary>
internal static class Search
{
	/// <summary>The field stands on the upper edge of the book, the first row of the list begins at Top.</summary>
	private const float X = 40, Y = -36, FieldW = 364, FieldH = 39, RowH = 33, Top = 8;
	private const int Most = 8, Longest = 40;

	private class Names { public Dictionary<string, string[]> items = new(), npcs = new(); public List<string[]> places = new(); }

	/// <summary>The field takes the keyboard.</summary>
	public static bool Active { get; private set; }
	private static string text = "";
	private static Names names = new();
	private static Finder finder;
	private static string culture;
	private static List<Finder.Found> found = new();
	/// <summary>Opened at the end of the frame, when all pages are drawn.</summary>
	private static Finder.Found open;
	private static int chosen, idle, blink;
	private static bool held, over, overCross;
	private static Vector2 mouse;
	private static float lift, unroll;

	public static void Load(Mod mod)
	{
		names = JsonSerializer.Deserialize<Names>(mod.GetFileBytes("Assets/names.json"), new JsonSerializerOptions { IncludeFields = true });
		finder = null;
	}

	public static void Unload()
	{
		Close();
		names = new();
		finder = null;
		found = new();
		open = null;
	}

	/// <summary>Empties the field and gives the keyboard back.</summary>
	public static void Close()
	{
		Active = false;
		text = "";
		found.Clear();
		open = null;
		chosen = 0;
		unroll = 0;
	}

	private static void Focus()
	{
		if (!Active)
			Main.clrInput();
		Active = true;
		blink = 0;
		Refresh();
		SoundEngine.PlaySound(SoundID.MenuTick);
	}

	/// <summary>Runs in every update. The game drops both marks by itself, so the keys can not stay blocked.</summary>
	internal static void Hold()
	{
		if (!Active)
			return;
		if (!Book.Open || Main.gameMenu || ++idle > 20)
		{
			Close();
			return;
		}
		PlayerInput.WritingText = true;
		Main.CurrentInputTextTakerOverride = keeper;
		// Enter must not open the chat
		Main.chatRelease = false;
	}
	private static readonly object keeper = new();

	// ---------- index ----------
	private static Finder Index()
	{
		if (finder != null && culture == Language.ActiveCulture.Name)
			return finder;
		culture = Language.ActiveCulture.Name;
		var f = new Finder();
		f.Add(Finder.Chapter, -1, 0, FargoGuide.T("Contents"));
		f.Add(Finder.Place, Wild.Index, 0, FargoGuide.T("Creatures"));
		foreach (var c in GuideData.Chapters)
			f.Add(Finder.Chapter, c.Index, 0, c.Name, c.ru[0], c.en[0]);
		for (int i = 0; i < Wild.Names.Count; i++)
			f.Add(Finder.Place, Wild.Lands + i, 1, Wild.Names[i], names.places.Find(p => p.Contains(Wild.Names[i])));
		f.Add(Finder.Place, Lore.Road, 0, FargoGuide.T("Road"), "Прохождение", "Порядок боссов", "Walkthrough", "Order of bosses");
		foreach (var (page, name, other) in Lore.All())
			f.Add(Finder.Place, page, 1, name, other);
		for (int n = 1; n < NPCLoader.NPCCount; n++)
			if (Wild.Has(n) && !(NPCID.Sets.NPCBestiaryDrawOffset.TryGetValue(n, out var o) && o.Hide))
				f.Add(Finder.Creature, n, Main.BestiaryDB.FindEntryByNPCID(n) is { Info.Count: > 0 } ? 1 : 2, Lang.GetNPCNameValue(n), names.npcs.GetValueOrDefault(n < NPCID.Count ? "Terraria/" + n : NPCLoader.GetNPC(n).FullName));
		// slimes of other colours are described on the page of the blue one, those of the Corruption on their own
		for (int n = -1; n >= -10; n--)
			if (Lang.GetNPCNameValue(n) is { Length: > 0 } slime && ContentSamples.NpcsByNetId.TryGetValue(n, out var kinOf))
				f.Add(Finder.Creature, kinOf.type, 2, slime, names.npcs.GetValueOrDefault("Terraria/" + n));
		for (int t = 1; t < ItemLoader.ItemCount; t++)
		{
			string name = Lang.GetItemNameValue(t), id = t < ItemID.Count ? "Terraria/" + t : ItemLoader.GetItem(t).FullName;
			if (name.Length > 0 && !ItemID.Sets.Deprecated[t] && !id.StartsWith("ModLoader/Unloaded"))
				f.Add(Finder.Item, t, GuideData.ByType.ContainsKey(t) ? 1 : 2, name, names.items.GetValueOrDefault(id));
		}
		return finder = f;
	}

	private static void Refresh()
	{
		chosen = 0;
		found = text.Trim().Length == 0 ? new() : Index().Find(text, Most, q => q.Kind != Finder.Chapter || q.Id < 0 || Progress.Unlocked(q.Id));
	}

	private static void Go(Finder.Found q)
	{
		Close();
		if (q.Kind == Finder.Chapter)
			Book.Jump(q.Id);
		else if (q.Kind != Finder.Creature)
			Book.ShowCard(q.Id);
		// a boss has a whole chapter, as everywhere in the book
		else if (Progress.ChapterOf(q.Id) is { } k && GuideData.Chapters.FindIndex(c => c.k == k) is var i && i >= 0 && Progress.Unlocked(i))
			Book.Jump(i);
		else
			Book.ShowCard(-q.Id);
	}

	// ---------- input ----------
	/// <summary>Before the pages: takes the keys and the mouse when they belong to the field.</summary>
	public static void Input()
	{
		idle = 0;
		bool now = Main.mouseLeft || Main.mouseRight, press = now && !held, moved = Main.MouseScreen != mouse;
		held = now;
		mouse = Main.MouseScreen;
		if (Active)
			Typing();
		bool list = Active && text.Length > 0;
		over = Book.In(X, Y, FieldW, FieldH);
		overCross = text.Length > 0 && Book.In(X + FieldW - 32, Y + 4, 26, FieldH - 8);
		if (!over && !(list && Book.In(X + 8, Y + FieldH, FieldW - 16, Top + unroll + 14)))
		{
			if (press && Active)
				Active = false;
			return;
		}
		Main.LocalPlayer.mouseInterface = true;
		PlayerInput.LockVanillaMouseScroll("FargoGuide/Search");
		int row = over ? -1 : Enumerable.Range(0, found.Count).FirstOrDefault(i => Book.In(X + 8, Top + i * RowH, FieldW - 16, RowH), -1);
		if (row >= 0 && (moved || press))
			chosen = row;
		if (press && over)
		{
			// right click empties the field, as in other search fields of the game
			if (Main.mouseRight || overCross)
				text = "";
			Focus();
		}
		else if (press && row >= 0 && Main.mouseLeft)
			open = found[row];
		if (press)
			Main.mouseLeftRelease = Main.mouseRightRelease = false;
		// nothing below the field may react in this frame
		Book.Clicked();
		Book.Mouse = false;
	}

	private static void Typing()
	{
		PlayerInput.WritingText = true;
		Main.instance.HandleIME();
		string s = Main.GetInputText(text);
		if (s.Length > Longest)
			s = s[..Longest];
		if (s != text)
		{
			text = s;
			blink = 0;
			Refresh();
			SoundEngine.PlaySound(SoundID.MenuTick);
		}
		static bool Hit(Keys k) => Main.inputText.IsKeyDown(k) && Main.oldInputText.IsKeyUp(k);
		if (Main.inputTextEscape || Hit(Keys.Escape))
		{
			// the same press must not close the book
			Main.blockKey = Keys.Escape.ToString();
			Close();
			SoundEngine.PlaySound(SoundID.MenuClose);
		}
		else if (found.Count > 0)
		{
			if (Hit(Keys.Down))
				chosen = (chosen + 1) % found.Count;
			if (Hit(Keys.Up))
				chosen = (chosen + found.Count - 1) % found.Count;
			if (Main.inputTextEnter || Hit(Keys.Enter))
				open = found[chosen];
		}
	}

	// ---------- drawing ----------
	/// <summary>After the pages: the field and its list lie on top of everything.</summary>
	public static void Draw()
	{
		if (!Book.Open)
			return;
		Book.Th = 0;
		bool list = Active && text.Trim().Length > 0;
		lift = Book.Glided(lift, Active ? 1 : over ? .6f : 0, .25f);
		unroll = Book.Glided(unroll, list ? Math.Max(1, found.Count) * RowH : 0, .30f);
		if (unroll > 2)
			List(list);
		Field(Y - 3 * lift);
		if (Active)
			Main.instance.DrawWindowsIMEPanel(Book.P(X + 40, Y - 34));
		if (open is not { } q)
			return;
		SoundEngine.PlaySound(SoundID.MenuTick);
		Go(q);
	}

	/// <summary>Stitched cloth, the same as the tabs, closed at both ends.</summary>
	private static void Cloth(float x, float y, float w, float h, Color c)
	{
		// the rounded end stands at both sides, a part of the straight edge is repeated between them
		var t = Book.Tex("Tab");
		const int from = 60, end = 97;
		float k = h / t.Height, cap = (t.Width - end) * k;
		int n = Math.Max(1, (int)MathF.Round((w - 2 * cap) / ((end - from) * k * 1.25f)));
		float step = (w - 2 * cap) / n;
		var corner = new Rectangle(end, 0, t.Width - end, t.Height);
		Book.Img(t, x, y, cap, h, c, corner, SpriteEffects.FlipHorizontally);
		for (int i = 0; i < n; i++)
			Book.Img(t, x + cap + i * step, y, step, h, c, new Rectangle(from, 0, end - from, t.Height));
		Book.Img(t, x + w - cap, y, cap, h, c, corner);
	}

	private static void Field(float y)
	{
		Cloth(X + 2, y + 3, FieldW, FieldH, Color.Black * .28f);
		if (Active)
			Cloth(X - 4, y - 4, FieldW + 8, FieldH + 8, new Color(255, 244, 214));
		Cloth(X, y, FieldW, FieldH, Color.Lerp(new Color(222, 204, 176), new Color(250, 236, 208), lift));
		var ink = Color.Lerp(Book.Ink, Book.Red, over && !overCross && !Active ? 1 : 0);
		// magnifier
		Book.Ring(X + 15, y + 7, 16, 16, ink, 2, 3);
		Book.Line(new[] { new Vector2(X + 19, y + 14), new Vector2(X + 20.5f, y + 11), new Vector2(X + 23, y + 10) }, ink * .6f, 1.1f, 2, .2f);
		Book.Line(new[] { new Vector2(X + 29.5f, y + 21.5f), new Vector2(X + 37, y + 29.5f) }, ink, 5.2f, 4, .3f);
		float left = X + 46, room = FieldW - 46 - (text.Length > 0 ? 38 : 18), s = .94f;
		string t = text;
		if (t.Length == 0 && !Active)
			t = FargoGuide.T("SearchHint");
		if (text.Length > 0)
			// the end of a long name is what is being typed
			while (t.Length > 1 && Book.Width(t, s) > room)
				t = t[1..];
		else if (t.Length > 0)
			s = Math.Min(s, s * room / Math.Max(1, Book.Width(t, s)));
		Book.Text(t, left, y + FieldH / 2 - 12 * s, s, text.Length > 0 ? Book.Ink : Book.Ink * .55f);
		if (Active && blink++ % 50 < 28)
		{
			float at = left + (t.Length > 0 ? Book.Width(t, s) + 3 : 1);
			Book.Line(new[] { new Vector2(at, y + 9), new Vector2(at, y + FieldH - 9) }, Book.Ink, 1.7f, 1, .2f);
		}
		if (text.Length == 0)
			return;
		float cx = X + FieldW - 19, cy = y + FieldH / 2;
		var c = overCross ? Book.Red : Book.Ink * .7f;
		Book.Line(new[] { new Vector2(cx - 5, cy - 5), new Vector2(cx + 5, cy + 5) }, c, 2, 6, .4f);
		Book.Line(new[] { new Vector2(cx + 5, cy - 5), new Vector2(cx - 5, cy + 5) }, c, 2, 8, .4f);
	}

	/// <summary>Ruled paper of any length. One row of the list is one line of the paper.</summary>
	private static void Paper(float x, float w, float h, Color c)
	{
		var t = Book.Tex("Note");
		const int line = 22, first = 22, last = 176;
		void Part(float y, float height, int from, float px) => Book.Img(t, x, y, w, height, c, new Rectangle(0, from, t.Width, Math.Max(1, (int)MathF.Round(px))));
		Part(Top - RowH, RowH, 0, first);
		const float full = (last - first) / line * RowH;
		for (float y = 0; y < h; y += full)
			Part(Top + y, Math.Min(full, h - y), first, Math.Min(full, h - y) / RowH * line);
		Part(Top + h, 15, last, t.Height - last);
	}

	private static void List(bool on)
	{
		float x = X + 8, w = FieldW - 16, all = Book.Alpha;
		Paper(x + 4, w, unroll + 5, Color.Black * .30f);
		Paper(x, w, unroll, new Color(255, 250, 236));
		if (on && found.Count == 0)
			Book.Text(FargoGuide.T("SearchNone"), x + 18, Top + RowH / 2 - 11, .88f, Book.Faded);
		for (int i = 0; on && i < found.Count; i++)
		{
			Book.Alpha = all * Math.Clamp(unroll / RowH - i, 0, 1);
			if (Book.Alpha < .05f)
				continue;
			Row(found[i], i, x, Top + i * RowH, w);
		}
		Book.Alpha = all;
		// icons are drawn in one pass at the end
		Book.Flush();
	}

	private static void Row(Finder.Found q, int i, float x, float y, float w)
	{
		bool on = i == chosen;
		if (on)
		{
			// two strokes of a marker
			Book.Img(Book.Tex("Pixel"), x + 9, y + 3, w - 22, RowH - 9, Book.Paint * .22f);
			Book.Img(Book.Tex("Pixel"), x + 13, y + 6, w - 22, RowH - 9, Book.Paint * .22f);
			Book.Line(new[] { new Vector2(x + 10, y + RowH - 1.5f), new Vector2(x + w * .5f, y + RowH - .5f), new Vector2(x + w - 10, y + RowH - 2) }, Book.Red, 1.8f, i + 2);
		}
		float cx = x + 28, cy = y + RowH / 2;
		if (q.Kind == Finder.Item)
			Book.Thing(q.Id, cx - 14, cy - 14, 28, 28, tick: false);
		else if (q.Kind == Finder.Creature)
			Book.Mob(q.Id, cx - 15, cy - 14, 30, 28, max: 2, link: false);
		else if (q.Kind == Finder.Chapter)
			Book.Icon(q.Id, cx, cy, 30);
		else if (q.Id == Lore.Road)
			Book.Pixels(Measure.Ready(Terraria.GameContent.TextureAssets.Item[Terraria.ID.ItemID.TrifoldMap]), null, cx, cy, 28, 28);
		else if (Lore.IsBuff(q.Id))
			Book.Pixels(Measure.Ready(Terraria.GameContent.TextureAssets.Buff[q.Id - Lore.Buffs]), null, cx, cy, 28, 28);
		else if (Lore.Is(q.Id))
			Book.Icon(-3, cx, cy, 30);
		else if (Wild.Sign(q.Name) is { } sign)
			Book.Sign(sign, cx, cy, 28);
		else
			Book.Icon(-2, cx, cy, 30);
		string kind = FargoGuide.T(Lore.IsBuff(q.Id) ? "SearchEffect" : Lore.Is(q.Id) ? "SearchLore" : "Search" + Finder.Kinds[q.Kind]);
		float k = Book.Width(kind, .74f), room = w - 50 - k - 28, s = Math.Min(.92f, .92f * room / Math.Max(1, Book.Width(q.Name, .92f)));
		Book.Text(q.Name, x + 50, cy - 12 * s, s, on ? Book.Red : Book.Ink);
		Book.Text(kind, x + w - 16 - k, cy - 8, .74f, Book.Faded);
	}
}

/// <summary>Holds the keyboard for the field and lets it go when the book or the world is closed.</summary>
public class SearchKeys : ModSystem
{
	public override void UpdateUI(GameTime gameTime) => Search.Hold();
	public override void OnWorldUnload() => Search.Close();
}

// ---------- finder ----------
/// <summary>Finds names by what was typed: the whole name, its beginning, a word of it, a part of it, and at last names with a mistake in them. It knows nothing about the game.</summary>
internal class Finder
{
	public const int Chapter = 0, Place = 1, Creature = 2, Item = 3;
	public static readonly string[] Kinds = { "Chapter", "Place", "Creature", "Item" };

	/// <summary>Group: smaller goes first among equally good names.</summary>
	public class Found { public int Kind, Id, Group; public string Name, Key; }

	private class Name { public Found Of; public string Text, Solid; public int[] Words; }

	private readonly List<Name> all = new();
	// every word is kept once, so a mistake is looked for only once in each word
	private readonly Dictionary<string, int> number = new();
	private readonly List<string> words = new(), sounds = new();
	private const int No = 1000;

	public void Add(int kind, int id, int group, string name, params string[] other)
	{
		var of = new Found { Kind = kind, Id = id, Group = group, Name = name, Key = Plain(name) };
		foreach (string s in (other ?? Array.Empty<string>()).Append(name).Where(q => q != null).Select(Plain).Distinct())
			if (s.Length > 0)
				all.Add(new Name { Of = of, Text = s, Solid = s.Replace(" ", ""), Words = s.Split(' ').Select(Number).ToArray() });
	}

	private int Number(string w)
	{
		if (number.TryGetValue(w, out int n))
			return n;
		words.Add(w);
		sounds.Add(Sound(w));
		return number[w] = words.Count - 1;
	}

	public List<Found> Find(string typed, int most, Func<Found, bool> may = null)
	{
		string q = Plain(typed);
		var res = Look(q, most, may, 1);
		// perhaps the wrong keyboard layout was on
		if (res.Count == 0)
			res = Look(Plain(Layout(typed)), most, may, 0);
		// no such name: at least half of the words
		return res.Count > 0 || !q.Contains(' ') ? res : Look(q, most, may, 2);
	}

	/// <param name="guess">0: as it is typed, 1: with mistakes, 2: some words may be missing too.</param>
	private List<Found> Look(string q, int most, Func<Found, bool> may, int guess)
	{
		if (q.Length == 0)
			return new();
		string solid = q.Replace(" ", "");
		var parts = q.Split(' ');
		var cost = parts.Select(p => Costs(p, false)).ToArray();
		var hits = new List<(int score, Name n)>();
		foreach (var n in all)
		{
			int s = n.Text == q || n.Solid == solid ? 0
				: n.Text.StartsWith(q, StringComparison.Ordinal) || solid.Length > 2 && n.Solid.StartsWith(solid, StringComparison.Ordinal) ? 1
				: Sum(n, cost) < No ? 2
				// without spaces only long pieces make sense, short ones are found across two words
				: n.Text.Contains(q, StringComparison.Ordinal) || solid.Length > 5 && n.Solid.Contains(solid, StringComparison.Ordinal) ? 3 : No;
			if (s < No)
				hits.Add((s, n));
		}
		var res = Best(hits, most, may);
		if (res.Count == most || guess == 0)
			return res;
		// there is room left: maybe there is a mistake in the word
		cost = parts.Select(p => Costs(p, true)).ToArray();
		var known = hits.Select(h => h.n).ToHashSet();
		int[] miss = null;
		if (guess == 2)
		{
			// the rarer a word is, the more it matters
			var often = cost.Select(c => all.Count(n => n.Words.Any(w => c[w] < No))).ToArray();
			miss = often.Select(a => 20 + often.Count(b => b > a)).ToArray();
		}
		foreach (var n in all)
			if (!known.Contains(n) && Sum(n, cost, miss) is var s && s < No)
				hits.Add((10 + s, n));
		return Best(hits, most, may);
	}

	private static int Sum(Name n, int[][] cost, int[] miss = null)
	{
		int sum = 0, missed = 0;
		for (int i = 0; i < cost.Length; i++)
		{
			int min = No;
			foreach (int w in n.Words)
				min = Math.Min(min, cost[i][w]);
			if (min < No)
				sum += min;
			else if (miss != null && ++missed * 2 <= cost.Length)
				sum += miss[i];
			else
				return No;
		}
		return sum;
	}

	private static List<Found> Best(List<(int score, Name n)> hits, int most, Func<Found, bool> may)
	{
		hits.Sort((a, b) =>
		{
			int d = a.score - b.score;
			if (d == 0) d = a.n.Of.Group - b.n.Of.Group;
			if (d == 0) d = a.n.Of.Key.Length - b.n.Of.Key.Length;
			if (d == 0) d = string.CompareOrdinal(a.n.Of.Key, b.n.Of.Key);
			if (d == 0) d = a.n.Of.Kind - b.n.Of.Kind;
			return d != 0 ? d : a.n.Of.Id - b.n.Of.Id;
		});
		// a chapter tells more than the card of its own boss or Soul
		var told = new HashSet<string>();
		foreach (var (_, n) in hits)
			if (n.Of.Kind == Chapter && (may == null || may(n.Of)))
				told.Add(n.Of.Key);
		var res = new List<Found>();
		var seen = new HashSet<(int, string)>();
		foreach (var (_, n) in hits)
		{
			var f = n.Of;
			if (f.Kind >= Creature && told.Contains(f.Key) || seen.Contains((f.Kind, f.Key)) || may != null && !may(f))
				continue;
			seen.Add((f.Kind, f.Key));
			res.Add(f);
			if (res.Count == most)
				break;
		}
		return res;
	}

	/// <summary>How badly every known word fits this one: 0 the same, 1 begins with it, more for mistakes.</summary>
	private int[] Costs(string q, bool guess)
	{
		var res = new int[words.Count];
		int limit = !guess || q.Length < 4 ? 0 : q.Length < 8 ? 1 : 2;
		string sound = guess ? Sound(q) : "";
		bool ru = Cyrillic(q);
		var row = new int[3][];
		for (int i = 0; i < 3; i++)
			row[i] = new int[q.Length + 40];
		for (int i = 0; i < res.Length; i++)
		{
			string w = words[i];
			int c = w == q ? 0 : w.StartsWith(q, StringComparison.Ordinal) ? 1 : No;
			if (c == No && guess)
			{
				if (Cyrillic(w) != ru)
				{
					// an English name written by ear in Russian letters, or the other way round
					string s = sounds[i];
					if (sound.Length > 1)
						c = s == sound ? 2 : sound.Length > 3 && s.StartsWith(sound, StringComparison.Ordinal) ? 4
							: sound.Length > 4 && Typos(sound, s, sound.Length < 8 ? 1 : 2, row) is var (e, _) && e < No ? 4 + e : No;
				}
				else if (limit > 0 && Typos(q, w, limit, row) is var (whole, start))
					// people seldom miss the first letter
					c = Math.Min(No, Math.Min(whole * 3, start * 3 + 1) + (w[0] == q[0] ? 0 : 1));
			}
			res[i] = c;
		}
		return res;
	}

	/// <summary>Wrong, missing, extra and swapped letters (Damerau-Levenshtein). Start: only the beginning of the word is compared, for names that are not typed to the end yet.</summary>
	private static (int whole, int start) Typos(string q, string word, int limit, int[][] row)
	{
		int n = q.Length, m = Math.Min(word.Length, n + limit);
		if (m < n - limit)
			return (No, No);
		var (a, b, c) = (row[0], row[1], row[2]);
		int start = No;
		for (int j = 0; j <= n; j++)
			b[j] = j;
		for (int i = 1; i <= m; i++)
		{
			c[0] = i;
			int min = i;
			for (int j = 1; j <= n; j++)
			{
				int d = Math.Min(Math.Min(b[j], c[j - 1]) + 1, b[j - 1] + (word[i - 1] == q[j - 1] ? 0 : 1));
				if (i > 1 && j > 1 && word[i - 1] == q[j - 2] && word[i - 2] == q[j - 1])
					d = Math.Min(d, a[j - 2] + 1);
				c[j] = d;
				min = Math.Min(min, d);
			}
			if (c[n] <= limit)
				start = Math.Min(start, c[n]);
			if (min > limit)
				return (No, start);
			(a, b, c) = (b, c, a);
		}
		return (word.Length == m && b[n] <= limit ? b[n] : No, start);
	}

	private static bool Cyrillic(string s) => s[0] is >= '\u0400' and < '\u0500';

	/// <summary>Small letters and digits only, one space between words.</summary>
	public static string Plain(string s)
	{
		var b = new StringBuilder(s.Length);
		foreach (char c in s.ToLowerInvariant())
			if (char.IsLetterOrDigit(c))
				b.Append(c == 'ё' ? 'е' : c);
			else if (c is not ('\'' or '’' or '‘' or '`' or '"' or '«' or '»' or '“' or '”' or '„') && b.Length > 0 && b[^1] != ' ')
				b.Append(' ');
		return b.ToString().TrimEnd();
	}

	private const string En = "qwertyuiop[]asdfghjkl;'zxcvbnm,.`", Ru = "йцукенгшщзхъфывапролджэячсмитьбюё";
	private static string Layout(string s)
	{
		bool ru = s.Any(c => c is >= '\u0400' and < '\u0500');
		return new(s.ToLowerInvariant().Select(c => (ru ? Ru : En).IndexOf(c) is var i && i >= 0 ? (ru ? En : Ru)[i] : c).ToArray());
	}

	private static readonly string[] letters = { "а", "a", "б", "b", "в", "v", "г", "g", "д", "d", "е", "e", "ж", "J", "з", "z", "и", "i", "й", "i", "к", "k", "л", "l", "м", "m", "н", "n", "о", "o", "п", "p", "р", "r", "с", "s", "т", "t", "у", "u", "ф", "f", "х", "h", "ц", "ts", "ч", "C", "ш", "S", "щ", "S", "ъ", "", "ы", "i", "ь", "", "э", "e", "ю", "iu", "я", "ia" };
	private static readonly string[] english = { "tch", "C", "ch", "C", "sh", "S", "zh", "J", "dge", "J", "igh", "ai", "ph", "f", "th", "t", "kh", "h", "wh", "v", "ck", "k", "qu", "kv", "oo", "u", "ee", "i", "ea", "i", "ay", "ei", "ey", "ei", "ow", "ou", "ce", "se", "ci", "si", "cy", "si", "c", "k", "q", "k", "x", "ks", "j", "J", "w", "v", "y", "i" };

	/// <summary>How a word sounds, written in the same letters for both languages: Hellstone and хеллстоун become equal.</summary>
	private static string Sound(string w)
	{
		bool ru = Cyrillic(w);
		if (ru)
			w = w.Replace("дж", "ж");
		// a silent e at the end changes the vowel before it: blade, stone
		else if (w.Length > 3 && w[^1] == 'e' && "aiou".IndexOf(w[^3]) is var v && v >= 0 && !"aeiou".Contains(w[^2]))
			w = w[..^3] + new[] { "ei", "ai", "ou", "u" }[v] + (w[^2] == 'c' ? 's' : w[^2] == 'g' ? 'j' : w[^2]);
		var l = ru ? letters : english;
		var b = new StringBuilder();
		for (int i = 0; i < w.Length;)
		{
			int k = 0;
			while (k < l.Length && string.CompareOrdinal(w, i, l[k], 0, l[k].Length) != 0)
				k += 2;
			string to = k < l.Length ? l[k + 1] : w[i].ToString();
			i += k < l.Length ? l[k].Length : 1;
			foreach (char c in to)
				if (b.Length == 0 || b[^1] != c)
					b.Append(c);
		}
		return b.ToString();
	}
}
