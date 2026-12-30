using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>
/// What the game itself knows about creatures: where they live, what is written about them and who their neighbours are.
/// Pages are numbered like this: an item is its own type, a creature is its type with a minus, a place is Lands + its number, the list of places is Index.
/// </summary>
internal static class Wild
{
	public const int Lands = 10_000_000, Index = 20_000_000;

	private static readonly Dictionary<int, List<string>> places = new(), when = new();
	private static readonly Dictionary<string, List<int>> living = new();
	private static readonly List<string> names = new();
	private static string built;
	/// <summary>Picture of a place as the bestiary paints it, its colour and its small sign.</summary>
	private static readonly Dictionary<string, (Microsoft.Xna.Framework.Graphics.Texture2D t, Color c)> views = new();
	private static readonly Dictionary<string, Point> signs = new();
	private static readonly Dictionary<string, string> keys = new();

	// time and weather are written apart from the place
	private static readonly HashSet<string> times = new()
	{
		"Bestiary_Times.DayTime", "Bestiary_Times.NightTime", "Bestiary_Events.Rain", "Bestiary_Events.WindyDay", "Bestiary_Events.Sandstorm", "Bestiary_Events.Blizzard",
	};

	private static void Build()
	{
		if (built == Language.ActiveCulture.Name)
			return;
		built = Language.ActiveCulture.Name;
		places.Clear();
		when.Clear();
		living.Clear();
		names.Clear();
		views.Clear();
		signs.Clear();
		for (int n = 1; n < NPCLoader.NPCCount; n++)
		{
			var here = new List<string>();
			var time = new List<string>();
			bool hidden = NPCID.Sets.NPCBestiaryDrawOffset.TryGetValue(n, out var o) && o.Hide;
			foreach (var i in Entry(n)?.Info ?? new List<IBestiaryInfoElement>())
				if (i is SpawnConditionBestiaryInfoElement or SpawnConditionBestiaryOverlayInfoElement or ModBiomeBestiaryInfoElement && i is IFilterInfoProvider)
				{
					string key = ((IFilterInfoProvider)i).GetDisplayNameKey(), text = Word(key);
					if (text == key || text.Length == 0)
						continue;
					if (i is IBestiaryBackgroundImagePathAndColorProvider v && v.GetBackgroundImage() is { } image && !views.ContainsKey(text))
					{
						if (!image.IsLoaded)
							Terraria.Main.Assets.Request<Microsoft.Xna.Framework.Graphics.Texture2D>(image.Name, ReLogic.Content.AssetRequestMode.ImmediateLoad);
						views[text] = (image.Value, v.GetBackgroundColor() ?? Color.White);
					}
					if (i is FilterProviderInfoElement && typeof(FilterProviderInfoElement).GetField("_filterIconFrame", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(i) is Point sign)
						signs[text] = sign;
					keys[text] = key;
					var to = times.Contains(key) ? time : here;
					if (!to.Contains(text))
						to.Add(text);
				}
			places[n] = here;
			when[n] = time;
			if (hidden || ContentSamples.NpcsByNetId[n] is var s && (s.townNPC || s.boss || s.lifeMax <= 1 || Main(n)) || Lang.GetNPCNameValue(n).Length == 0)
				continue;
			foreach (string p in here)
				(living.TryGetValue(p, out var l) ? l : living[p] = new()).Add(n);
		}
		names.AddRange(living.Where(q => q.Value.Count > 1 || keys[q.Key].EndsWith(".Meteor")).OrderBy(q => q.Key, StringComparer.CurrentCulture).Select(q => q.Key));
	}

	/// <summary>Bosses have chapters of their own.</summary>
	private static bool Main(int npc) => GuideData.Chapters.Any(c => c.b.Any(b => (!b.Mini || c.k == "champ") && b.Type == npc));

	private static BestiaryEntry Entry(int npc) => Terraria.Main.BestiaryDB.FindEntryByNPCID(npc) is { Info: { Count: > 0 } } e ? e : null;

	public static List<string> Places(int npc) { Build(); return places.GetValueOrDefault(npc) ?? new(); }
	public static List<string> When(int npc) { Build(); return when.GetValueOrDefault(npc) ?? new(); }
	public static List<string> Names { get { Build(); return names; } }
	/// <summary>Page of a place, 0 if the place has none.</summary>
	public static int Page(string place) { Build(); int i = names.IndexOf(place); return i < 0 ? 0 : Lands + i; }
	public static string Name(int page) { Build(); return page - Lands is var i && i >= 0 && i < names.Count ? names[i] : ""; }
	/// <summary>Creatures of a place, every name once.</summary>
	public static List<int> Living(string place) { Build(); return living.TryGetValue(place, out var l) ? l.DistinctBy(Lang.GetNPCNameValue).ToList() : new(); }

	public static (Microsoft.Xna.Framework.Graphics.Texture2D t, Color c)? View(string place) { Build(); return place != null && views.TryGetValue(place, out var v) ? v : null; }
	private static readonly Dictionary<Microsoft.Xna.Framework.Graphics.Texture2D, float> glows = new();
	/// <summary>How much light a very dark view needs, so that something is seen on paper.</summary>
	public static float Glow(Microsoft.Xna.Framework.Graphics.Texture2D t)
	{
		if (glows.TryGetValue(t, out float g))
			return g;
		var px = new Color[t.Width * t.Height];
		t.GetData(px);
		float light = 0;
		foreach (var c in px)
			light += Math.Max(c.R, Math.Max(c.G, c.B));
		light /= px.Length;
		return glows[t] = light < 62 ? Math.Min(1, 62 / Math.Max(12, light) - 1) : 0;
	}
	public static Point? Sign(string place) { Build(); return place != null && signs.TryGetValue(place, out var v) ? v : null; }
	/// <summary>Chapter whose colours, pale views and drawings suit this place.</summary>
	public static string Mood(string place)
	{
		Build();
		if (place == null || !keys.TryGetValue(place, out string k))
			return null;
		k = k[(k.IndexOf('.') + 1)..];
		return k switch
		{
			"TheUnderworld" => "wof", "Jungle" or "UndergroundJungle" => "plant", "Snow" or "UndergroundSnow" => "deer", "TheDungeon" => "skel", "Ocean" => "baron", "Desert" or "UndergroundDesert" or "Oasis" => "coffin",
			"Sky" => "eri", "Meteor" => "ev_martian", "TheCorruption" or "UndergroundCorruption" => "eater", "Crimson" or "UndergroundCrimson" => "brain", "TheHallow" or "UndergroundHallow" => "hm", "TheTemple" => "golem", "SpiderNest" => "skel",
			"SurfaceMushroom" or "UndergroundMushroom" or "Surface" => "start", "Underground" or "Caverns" or "Granite" or "Marble" => "g_build", "Graveyard" or "NightTime" => "eye", "SolarPillar" or "VortexPillar" or "NebulaPillar" or "StardustPillar" => "ev_lunar",
			"BloodMoon" => "ev_blood", "Eclipse" => "ev_eclipse", "SlimeRain" => "ev_slime", "Goblins" => "ev_goblin", "Pirates" => "ev_pirate", "Martian" => "ev_martian", "PumpkinMoon" => "ev_pumpkin", "FrostMoon" => "ev_frost", "FrostLegion" => "ev_legion", "OldOnesArmy" => "ev_ooa",
			_ when k.StartsWith("Corrupt") => "eater", _ when k.StartsWith("Crimson") => "brain", _ when k.StartsWith("Hallow") => "hm",
			_ => null,
		};
	}

	/// <summary>Name of a place by the last part of its key in the bestiary.</summary>
	public static string Called(string key)
	{
		if (string.IsNullOrEmpty(key))
			return null;
		key = "Bestiary_" + (key.Contains('.') ? key : "Biomes." + key);
		return Word(key) is var t && t != key ? t : null;
	}

	/// <summary>An event is called like its chapter: the bestiary has other names for some of them.</summary>
	private static string Word(string key)
	{
		string ev = key switch
		{
			"Bestiary_Invasions.OldOnesArmy" => "ev_ooa", "Bestiary_Invasions.FrostLegion" => "ev_legion", "Bestiary_Invasions.Goblins" => "ev_goblin", "Bestiary_Invasions.Pirates" => "ev_pirate", "Bestiary_Events.Eclipse" => "ev_eclipse", _ => null,
		};
		return ev != null && GuideData.Chapters.Find(c => c.k == ev) is { } chapter ? chapter.Name : Language.GetTextValue(key);
	}

	/// <summary>What the bestiary of the game says about the creature.</summary>
	public static string Story(int npc)
	{
		foreach (var i in Entry(npc)?.Info ?? new List<IBestiaryInfoElement>())
			if (i is FlavorTextBestiaryInfoElement f && typeof(FlavorTextBestiaryInfoElement).GetField("_key", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(f) is string key && Language.GetTextValue(key) is { Length: > 0 } t && t != key)
				return Info.Dots(t.Replace("\n", " "));
		return null;
	}

	/// <summary>Is there anything to open for this creature.</summary>
	public static bool Has(int npc) => npc > 0 && npc < NPCLoader.NPCCount && Lang.GetNPCNameValue(npc).Length > 0;
}

/// <summary>View of a place, as if it was cut out and glued in. A creature may stand in front of it.</summary>
internal class Photo : Block
{
	private readonly string place, who, view;
	private readonly int npc, seed, item;
	private readonly float ph;
	private readonly bool label;
	/// <param name="named">The name of the creature stands under the picture: nothing else on the page says it.</param>
	/// <param name="sky">Another view behind it than the usual one of this place, for creatures of the night.</param>
	/// <param name="label">Is the name of the place written under it. A resident only likes the place, he does not live there.</param>
	public Photo(string place, int npc, float w, int seed, int item = 0, bool named = false, string sky = null, bool label = true)
	{
		who = named && npc > 0 ? Lang.GetNPCNameValue(npc) : null;
		view = sky ?? place;
		this.label = label && place != null;
		this.item = item;
		this.place = place;
		this.npc = npc;
		this.seed = seed;
		W = w;
		ph = (w - 14) * .565f;
		H = ph + 14 + (this.label ? 24 : 0) + (who != null ? 20 : 0);
	}
	public override IEnumerable<int> Things => npc > 0 ? new[] { -npc } : item > 0 ? new[] { item } : Array.Empty<int>();
	public override void Draw(float x, float y)
	{
		var pix = Book.Tex("Pixel");
		Book.Img(pix, x + 3, y + 5, W, H, Book.Ink * .20f);
		Book.Img(pix, x, y, W, H, new Color(252, 247, 234));
		if (Wild.View(view) is { } v)
			// an eclipse or a night is painted so dark in the bestiary that nothing is seen on paper
			Book.Fill(v.t, x + 7, y + 7, W - 14, ph, v.c.R + v.c.G + v.c.B < 240 ? Color.Lerp(v.c, Color.White, .38f) : v.c);
		else
			Book.Img(pix, x + 7, y + 7, W - 14, ph, new Color(226, 214, 190));
		if (Wild.View(view) is { } dark && Wild.Glow(dark.t) is > 0 and var glow)
			Book.Fill(dark.t, x + 7, y + 7, W - 14, ph, new Color(glow, glow, glow, 0f));
		if (item > 0)
		{
			float z = Math.Min(ph * .62f, 74);
			Book.Thing(item, x + W / 2 - z / 2, y + 7 + ph / 2 - z / 2, z, z);
		}
		if (npc > 0)
		{
			if (Progress.ChapterOf(npc) is { } boss)
				Book.Boss(npc, boss, x + 18, y + 12, W - 36, ph - 10);
			else
			{
				// what shines in the dark is seen by its light
				bool shines = view != place && ContentSamples.NpcsByNetId[npc].lifeMax <= 5;
				if (shines)
					Book.Halo(x + W / 2, y + 7 + ph / 2, ph * .5f - 1, new Color(226, 255, 120, 0) * .62f);
				Book.Mob(npc, x + 24, y + 14, W - 48, ph - 14, max: shines ? 5 : 3.5f, link: false);
			}
		}
		Book.Frame(x, y, W, H, Book.Ink * .75f, 1.3f, seed);
		Book.Frame(x + 7, y + 7, W - 14, ph, Book.Ink * .8f, 1.2f, seed + 3);
		// two bits of tape hold it
		(float th, Vector2 pv) = (Book.Th, Book.Pivot);
		foreach (var (dx, dy, a) in new[] { (8f, 0f, -.7f), (W - 8, 0f, .72f) })
		{
			Book.Pivot = new Vector2(x + dx, y + dy);
			Book.Th = a;
			Book.Img(pix, x + dx - 24, y + dy - 8, 48, 16, new Color(232, 214, 160) * .78f);
		}
		(Book.Th, Book.Pivot) = (th, pv);
		if (who != null)
		{
			float ws = Math.Min(.92f, .92f * (W - 24) / Math.Max(1, Book.Width(who, .92f)));
			Book.Text(who, x + (W - Book.Width(who, ws)) / 2, y + ph + 10, ws, Book.Ink);
			y += 20;
		}
		if (!label)
			return;
		int page = Wild.Page(place);
		float s = Math.Min(.86f, .86f * (W - 40) / Math.Max(1, Book.Width(place, .86f))), w = Book.Width(place, s) + (Wild.Sign(place) != null ? 24 : 0), at = x + (W - w) / 2;
		bool on = page != 0 && Book.In(x + 7, y + 7 - (who != null ? 20 : 0), W - 14, H - 9) && Book.Hover == 0;
		if (Wild.Sign(place) is { } sign)
		{
			Book.Sign(sign, at + 10, y + ph + 21, 22);
			at += 24;
		}
		Book.Text(place, at, y + ph + 12, s, on ? Book.Red : page != 0 ? Book.Accent : Book.Ink);
		if (page == 0)
			return;
		Book.Under(at, y + ph + 30, Book.Width(place, s), on ? Book.Red : Book.Accent * .7f, on ? 2 : 1.2f, seed);
		if (on)
			Book.Lead(page, place);
	}
}

/// <summary>Drawing of a boss that lives here. It opens the chapter of the boss.</summary>
internal class Lair : Block
{
	private readonly int c;
	private readonly string art;
	private readonly Vector2 size;
	public Lair(int c, float w, int seed, float tall = 176)
	{
		this.c = c;
		W = w;
		art = "Boss/" + GuideData.Chapters[c].k;
		size = Art.Has(art) ? Art.Fit(art, w, tall) : new Vector2(w, 60);
		H = size.Y + 26;
		Tilt = Lean(seed, .02f);
	}
	public override void Draw(float x, float y)
	{
		var ch = GuideData.Chapters[c];
		bool on = Book.In(x, y, W, H);
		if (Art.Has(art))
			Book.Soft(art, x + (W - size.X) / 2, y, size.X, size.Y, Color.White * (on ? 1 : .94f));
		else
			Book.Icon(c, x + W / 2, y + 28, 54);
		float s = Math.Min(1, W / Math.Max(1, Book.Width(ch.Name, 1f))), tw = Book.Width(ch.Name, s), tx = x + (W - tw) / 2;
		Book.Text(ch.Name, tx, y + size.Y + 1, s, on ? Book.Red : Book.Accent);
		Book.Under(tx, y + size.Y + 22, tw, on ? Book.Red : Book.Accent * .7f, on ? 2.2f : 1.4f, c);
		if (on)
			Book.LeadTo(c, ch.Name);
	}
}

/// <summary>Words that open another page: the name of a place or of a creature.</summary>
internal class Way : Block
{
	private readonly int page, npc, seed;
	private readonly List<string> text;
	private readonly float s, lead, box;
	private readonly List<string> notes;
	public Way(string text, int page, int npc, int seed, float w, float scale = .92f, string note = null)
	{
		this.page = page;
		this.npc = npc;
		this.seed = seed;
		s = scale;
		lead = s * 23.5f;
		box = npc > 0 ? 50 : 0;
		float left = box > 0 ? box + 8 : Wild.Sign(Wild.Name(page)) != null ? 32 : 0;
		this.text = Fit(text, w - left, s);
		notes = Fit(note, w - left, .80f);
		W = Math.Min(w, left + Math.Max(this.text.Max(q => Book.Width(q, s)), notes.Count == 0 ? 0 : notes.Max(q => Book.Width(q, .80f))) + 4);
		H = Math.Max(box, this.text.Count * lead + notes.Count * 18.4f) + 5;
		Tilt = Lean(seed, .02f);
	}
	public override IEnumerable<int> Things => npc > 0 ? new[] { -npc } : Array.Empty<int>();
	public override void Draw(float x, float y)
	{
		bool h = page != 0 && Book.In(x - 2, y - 2, W + 4, H + 2);
		float at = x;
		if (box > 0)
		{
			Book.Mob(npc, x, y, box, box - 2);
			at += box + 8;
		}
		else if (Wild.Sign(Wild.Name(page)) is { } sign)
		{
			Book.Sign(sign, x + 13, y + lead * .5f + 1, 28);
			at += 32;
		}
		var c = h ? Book.Red : page != 0 ? Book.Accent : Book.Ink;
		for (int i = 0; i < text.Count; i++)
		{
			Book.Text(text[i], at, y + i * lead, s, c);
			if (page != 0)
				Book.Under(at, y + (i + 1) * lead - 3, Book.Width(text[i], s), c * (h ? 1 : .7f), h ? 2 : 1.2f, seed + i);
		}
		Text(notes, at, y + text.Count * lead + 1, .80f, 18.4f, Book.Faded);
		if (h && npc > 0 && Progress.ChapterOf(npc) is { } boss)
			Book.LeadTo(GuideData.Chapters.FindIndex(c => c.k == boss), text[0]);
		else if (h)
			Book.Lead(page);
	}
}

/// <summary>
/// Everybody who lives in one place, on one page: strips of ground, each creature with its name. A large one stays larger than a small one,
/// but the difference is drawn milder than it is in the game, so that a bunny can be seen beside a golem.
/// </summary>
internal class Herd : Block
{
	/// <summary>Creatures that differ only in colour share one place and take turns in it.</summary>
	private record Kin(int[] All, string Name)
	{
		public int Now => All.Length == 1 ? All[0] : All[(int)(Main.GlobalTimeWrappedHourly / 1.2f) % All.Length];
	}
	private readonly List<(Kin who, float x, float feet, float lift, Vector2 z, List<string> name)> l = new();
	private readonly List<(float x, float y, float w)> ground = new();
	/// <summary>Creatures that are the same but for the colour stand together.</summary>
	public static List<int[]> Kinds(IEnumerable<int> all) => all.Distinct().GroupBy(n => n is >= NPCID.GemSquirrelAmethyst and <= NPCID.GemSquirrelAmber ? -1 : n is >= NPCID.GemBunnyAmethyst and <= NPCID.GemBunnyAmber ? -2 : NPCID.Sets.GoldCrittersCollection.Contains(n) ? -3 : n == NPCID.LostGirl ? NPCID.Nymph : n).Select(g => g.ToArray()).ToList();

	private readonly float ns, nl;
	private readonly int seed;
	private readonly Func<string, float, List<string>> wrap;
	/// <summary>Life and damage in this world: the samples of the game know only the Classic numbers.</summary>
	private readonly Dictionary<int, string> numbers = new();

	/// <summary>Size on paper: the longer side grows as the root of the real one.</summary>
	private static Vector2 Size(int npc, float g)
	{
		var real = Book.Stature(npc);
		bool worm = Book.Long(npc) != null;
		float d = Math.Max(real.X, real.Y), to = Math.Clamp(g * 47 * MathF.Sqrt(d / 46), 34, worm ? 230 : 168);
		// a dot of a sprite does not grow without end
		return real * Math.Min(to / d, 3.2f);
	}

	public Herd(IEnumerable<int> all, float w, float tall, int seed)
	{
		this.seed = seed;
		W = w;
		var list = new List<Kin>();
		foreach (int id in all.Distinct())
		{
			var real = new NPC();
			real.SetDefaults(id);
			if (real.lifeMax > 5)
				numbers[id] = FargoGuide.T("BeastShort", real.lifeMax, real.damage);
		}
		foreach (var ids in Kinds(all))
			list.Add(new Kin(ids, FargoGuide.T(ids[0] is >= NPCID.GemSquirrelAmethyst and <= NPCID.GemSquirrelAmber ? "KinSquirrels" : ids[0] is >= NPCID.GemBunnyAmethyst and <= NPCID.GemBunnyAmber ? "KinBunnies" : "KinGold") is var name && ids.Length > 1 && ids[0] != NPCID.LostGirl && ids[0] != NPCID.Nymph ? name : Lang.GetNPCNameValue(ids[0] == NPCID.LostGirl ? NPCID.Nymph : ids[0])));
		var wraps = new Dictionary<(string, int, float), List<string>>();
		wrap = (name, room) => wraps.TryGetValue((name, (int)room, ns), out var q) ? q : wraps[(name, (int)room, ns)] = Fit(name, (int)room, ns);
		var words = list.Select(n => n.Name.Split(' ', '-').Max(q => Book.Width(q, 1))).ToList();
		var full = list.Select(n => Book.Width(n.Name, 1)).ToList();
		// the largest creatures with which the whole company still fits on the page: letters and the width of a name give way for them a little
		(float g, float s, float n) best = (.4f, .78f, 78);
		float score = 0;
		foreach (float s in list.Count > 20 ? new[] { .86f, .80f } : list.Count > 11 ? new[] { .92f, .86f } : new[] { .98f, .92f })
			foreach (float n in new[] { 112f, 98, 86, 76 })
			{
				float lo = .3f, hi = 2.4f;
				(ns, nl) = (s, s * 20.6f);
				for (int i = 0; i < 7; i++)
				{
					float g = (lo + hi) / 2;
					if (Lay(list, words, full, g, w, n) <= tall)
						lo = g;
					else
						hi = g;
				}
				float v = lo * MathF.Pow(s, .8f);
				if (v > score)
					(score, best) = (v, (lo, s, n));
			}
		(ns, nl) = (best.s, best.s * 20.6f);
		// a large company is seated in several ways, the one that leaves the most room for everybody is taken
		var order = list.Select((_, i) => i).ToList();
		var seats = order;
		var dice = new Random(seed);
		List<T> By<T>(List<T> q, List<int> o) => o.Select(i => q[i]).ToList();
		float least = Lay(list, words, full, best.g, w, best.n);
		for (int t = 0; t < (least > tall ? 90 : list.Count > 9 ? 16 : 0); t++)
		{
			order = order.OrderBy(_ => dice.Next()).ToList();
			var (a, b, c) = (By(list, order), By(words, order), By(full, order));
			float g = best.g * 1.04f;
			if (least > tall)
			{
				if (Lay(a, b, c, best.g, w, best.n) is var high && high < least)
					(least, seats) = (high, order);
				continue;
			}
			while (Lay(a, b, c, g, w, best.n) <= tall && g < 2.4f)
			{
				(best.g, seats) = (g, order);
				g *= 1.04f;
			}
		}
		H = Lay(By(list, seats), By(words, seats), By(full, seats), best.g, w, best.n);
		if (H > 400 && ground[^1].y < tall - 20)
			H = Math.Min(H, ground[^1].y + 8 + l.Max(q => q.name.Count) * nl);
		// what is left between the strips is not divided evenly
		if (H < tall - 12 && ground.Count > 1 && H > tall * .6f)
			Spread(tall - 4);
	}

	private float Lay(List<Kin> list, List<float> words, List<float> full, float g, float w, float wide)
	{
		l.Clear();
		ground.Clear();
		var r = new Random(seed * 31 + list.Count);
		float y = 0;
		for (int i = 0; i < list.Count;)
		{
			// one row: as many as fit beside each other
			var row = new List<(Kin who, float w, Vector2 z, List<string> name)>();
			float used = 0;
			const float gap = 7;
			for (; i < list.Count; i++)
			{
				var z = list[i].All.Select(q => Size(q, g)).Aggregate(Vector2.Max);
				float word = words[i] * ns + 2, cell = Math.Max(z.X, Math.Clamp(full[i] * ns + 2, word, Math.Max(word, wide)));
				if (row.Count > 0 && used + gap + cell > w)
					break;
				used += (row.Count > 0 ? gap : 0) + cell;
				row.Add((list[i], cell, z, wrap(list[i].Name, cell + 3)));
			}
			var lift = row.Select(q => ContentSamples.NpcsByNetId[q.who.All[0]] is { noGravity: true } ? 3 + (q.who.All[0] * 7 + seed) % 9 : 0f).ToArray();
			float high = row.Select((q, n) => q.z.Y + lift[n]).Max(), feet = y + high + 2, free = w - used;
			// uneven gaps: the free width is shared by chance
			var share = Enumerable.Range(0, row.Count + 1).Select(_ => .25f + (float)r.NextDouble()).ToArray();
			float sum = share.Sum(), x = free * share[0] / sum, x0 = x;
			for (int n = 0; n < row.Count; n++)
			{
				var q = row[n];
				l.Add((q.who, x + q.w / 2, feet, lift[n], q.z, q.name));
				x += q.w + (n < row.Count - 1 ? gap + free * share[n + 1] / sum : 0);
			}
			ground.Add((Math.Max(0, x0 - 6), feet, Math.Min(w, x + 6) - Math.Max(0, x0 - 6)));
			y = feet + 6 + row.Max(q => q.name.Count) * nl + 3;
		}
		// nobody stays alone on the last strip
		return y - 3 + (list.Count > 4 && ground.Count > 1 && l.Count(q => q.feet == ground[^1].y) == 1 ? 400 : 0);
	}

	private void Spread(float to)
	{
		var r = new Random(seed + 5);
		float free = to - H;
		var share = Enumerable.Range(0, ground.Count).Select(i => i == 0 ? .1f : .4f + (float)r.NextDouble()).ToArray();
		float sum = share.Sum(), add = 0;
		for (int i = 0; i < ground.Count; i++)
		{
			add += free * share[i] / sum;
			var (gx, gy, gw) = ground[i];
			for (int n = 0; n < l.Count; n++)
				if (l[n].feet == gy)
					l[n] = l[n] with { feet = gy + add };
			// marked as moved, so that two strips at one height are not taken for one
			ground[i] = (gx, gy + add + .001f, gw);
			for (int n = 0; n < l.Count; n++)
				if (l[n].feet == gy + add)
					l[n] = l[n] with { feet = gy + add + .001f };
		}
		H = to;
	}

	public int Rows => ground.Count;
	public override bool Open => true;
	public override void Occupy(Sheet s, float x, float y)
	{
		foreach (var (gx, gy, gw) in ground)
			s.Mark(x + gx - 2, y + gy - 5, gw + 4, 15);
		foreach (var (_, cx, feet, lift, z, name) in l)
		{
			float bw = z.X + 10, nw = name.Max(q => Book.Width(q, ns)) + 10;
			s.Mark(x + cx - bw / 2, y + feet - lift - z.Y - 5, bw, z.Y + lift + 6);
			s.Mark(x + cx - nw / 2, y + feet + 6, nw, name.Count * nl + 8);
		}
	}
	public override IEnumerable<int> Things => l.SelectMany(q => q.who.All).Select(q => -q);
	public override void Draw(float x, float y)
	{
		foreach (var (gx, gy, gw) in ground)
		{
			Book.Line(Enumerable.Range(0, 13).Select(i => new Vector2(x + gx + gw * i / 12, y + gy + MathF.Sin(i * 1.3f + seed) * 1.4f)).ToList(), Book.Ink * .70f, 1.4f, seed + (int)gy, .7f);
			for (int i = 0; i < gw / 34; i++)
			{
				float at = x + gx + 8 + i * 34 + 11 * MathF.Sin(i * 2.3f + seed + gy);
				Book.Line(new[] { new Vector2(at, y + gy + 2), new Vector2(at - 5, y + gy + 6) }, Book.Ink * .4f, 1.1f, i, .3f);
			}
		}
		for (int i = 0; i < l.Count; i++)
		{
			var (who, cx, feet, lift, box, name) = l[i];
			int npc = who.Now;
			// the feet stay on the ground, whoever stands here now
			var real = Book.Stature(npc);
			var z = real * Math.Min(box.X / real.X, box.Y / real.Y);
			Book.Mob(npc, x + cx - z.X / 2, y + feet - lift - z.Y, z.X, z.Y, numbers.GetValueOrDefault(npc), 99, (i + seed) % 2 == 1, exact: true);
			float nw = name.Max(q => Book.Width(q, ns));
			bool on = Book.In(x + cx - nw / 2, y + feet + 7, nw, name.Count * nl);
			for (int j = 0; j < name.Count; j++)
				Book.Text(name[j], x + cx - Book.Width(name[j], ns) / 2, y + feet + 7 + j * nl, ns, on ? Book.Red : Book.Ink);
			if (on && Progress.ChapterOf(npc) == null)
				Book.Lead(-npc);
		}
	}
}

internal static partial class Pages
{
	/// <summary>Chapter whose colours and drawings suit an article: they come from the place it is about.</summary>
	public static string Mood(int page)
	{
		if (global::FargoGuide.Lore.Is(page))
			return global::FargoGuide.Lore.Mood(page);
		if (page >= Wild.Lands)
			return Wild.Mood(Wild.Name(page)) ?? "contents";
		if (page < 0)
			return Wild.Places(-page).Select(Wild.Mood).FirstOrDefault(m => m != null) ?? "start";
		return Wild.Mood(Spot(page)) ?? Sources.Drops(page).Select(q => Progress.ChapterOf(q.npc)).FirstOrDefault(k => k != null) ?? (Origin.Of(page)?.b is { Length: > 0 } from && GuideData.Chapters.Any(c => c.k == from[0]) ? from[0] : null) ?? (GuideData.ByType.GetValueOrDefault(page) is { s: >= 0 } e && Progress.Unlocked(e.Stage) ? GuideData.Chapters[e.Stage].k : "contents");
	}

	/// <summary>Where a thing is got: written by hand, or the home of the creature that drops it.</summary>
	private static string Spot(int type) => Made(type) ? null : Found(type);

	/// <summary>A thing that is made and not found: its page is about the thing and not about the home of one of its parts.</summary>
	private static bool Made(int type) => Real(type).Count > 0 && (Origin.Of(type) is not { } o || o.k == "craft") && Sources.Drops(type).Count == 0;

	private static string Found(int type) => Wild.Called(Origin.Of(type)?.p) ?? Sources.Drops(type).Where(q => Progress.ChapterOf(q.npc) == null).Take(8).SelectMany(q => Wild.Places(q.npc)).FirstOrDefault(p => Wild.View(p) != null);

	/// <summary>Drawings of exactly this thing or creature, put down at once and not left to chance.</summary>
	private static void Draw(int id, int most)
	{
		foreach (string n in Art.Real.Where(q => q.Value.Contains(id) && Art.Has(q.Key)).Select(q => q.Key).Take(most))
			if (seen.Add(n))
				Place(w => new Sketch(n, w, w * .9f), 196, 212, 230);
	}

	/// <summary>Encyclopedia page of a creature.</summary>
	/// <param name="turn">Which attempt this is: when only a few words are left for the last spread, everything is laid out once more in another way.</param>
	public static List<Page> Beast(int npc, int turn = 0)
	{
		Start(Mood(-npc));
		rng = new Random(npc * 7919 + 5 + turn * 104729);
		left = new();
		facts = new();
		mobs = new();
		about = new() { -npc };
		kinds = false;
		dense = true;
		supply = 0;
		New(0);
		var s = new NPC();
		s.SetDefaults(npc);
		// the pale view and the colours belong to the place, the drawings to the creature itself, in another order on every page
		(scrawl, theme0) = Belongings.Of(npc, s, theme);
		theme0 = theme0.OrderBy(_ => rng.Next()).ToList();
		string name = Lang.GetNPCNameValue(npc);
		var h = new Heading(name, .68f, npc % 1000);
		Put(h, R(0, 16), 2);
		sheet.Mark(0, 0, Page.Width, h.H + 4);
		// the creature stands at one side and is as large as the paper allows
		bool right = rng.Next(2) == 0, wide = Book.Long(npc) != null;
		var here = Wild.Places(npc);
		float pw = wide ? 330 : R(236, 254), px = right ? Page.Width - pw - 6 : 4;
		// zombies and fireflies have no place in the bestiary, only a time: they come to the surface
		string scene = here.Find(p => Wild.View(p) != null) ?? (here.Count == 0 && Wild.When(npc).Count > 0 ? Wild.Called("Surface") : null);
		// who comes only at night is not shown under the sun
		string night = scene != null && scene == Wild.Called("Surface") && Wild.When(npc) is { Count: 1 } only && only[0] == Wild.Called("Times.NightTime") && Wild.View(only[0]) != null ? only[0] : null;
		var photo = new Photo(scene, npc, pw, npc % 50, sky: night, label: !s.townNPC || npc == NPCID.OldMan);
		Put(photo, px, h.H + 12);
		sheet.Mark(px - 4, h.H + 8, pw + 10, photo.H + 10);
		floor = h.H + 8;
		last = Vector2.Zero;
		if (s.lifeMax > 5)
			Might(npc, s);
		Home(npc, s, here, scene);
		BeastFacts(npc);
		BeastFargo(npc);
		Draw(-npc, 1);
		if (Wild.Story(npc) is { } story)
			Head("Story", w => new TextBlock(story, .92f, Book.Ink, w), 196, 230, 280, 340);
		// most residents are filmed from afar: a dark wall and a figure of a few dots
		if (Demos.Has(-npc) && (!s.townNPC || npc is NPCID.BestiaryGirl or NPCID.TownCat))
			Head(s.townNPC ? "Beast2Shows" : "Attacks", w => new Demo(-npc, w, 215, npc % 97), 270, 300, 330);
		// what does not work on it is worth knowing before the fight
		Proof(npc, s);

		var loot = Progress.Loot(npc).Select(d => (d, ev: false)).Concat(Progress.Loot(npc, true).Select(d => (d, ev: true))).DistinctBy(q => q.d.Type).ToList();
		var potions = loot.Where(q => Brewed(q.d)).ToList();
		loot = loot.Except(potions).ToList();
		bool Good(int t) => GuideData.ByType.ContainsKey(t) || ContentSamples.ItemsByType[t] is var i && (i.damage > 0 && i.ammo == 0 || i.accessory || i.defense > 0 && !i.vanity) || GuideData.UsedIn(t).Any(GuideData.ByType.ContainsKey) || Precious(t);
		// what is worn or held first, then what is made of the rest
		var good = loot.Where(q => Good(q.d.Type)).OrderByDescending(q => ContentSamples.ItemsByType[q.d.Type] is var i && (i.damage > 0 && i.ammo == 0 || i.accessory || i.defense > 0 && !i.vanity)).Take(12).ToList();
		if (Progress.Eternity && !Main.hardMode && Progress.Early(npc))
			Place(w => new TextBlock(FargoGuide.T("FixEarly"), .90f, Book.Ink, w), 206, 230, 262);
		if (good.Count > 0)
			Prey(good.Select(q => (GuideData.ByType.GetValueOrDefault(q.d.Type) ?? new Entry { Type = q.d.Type, c = "" }, q.d, q.ev)).ToList());
		var rest = loot.Where(q => !good.Contains(q)).ToList();
		if (rest.Count > 0)
			Head(good.Count > 0 ? "BeastRest" : "BeastDrops", true, w => new Stock(rest.Take(28).Select(q => Chance(q.d.Type, q.d, rest.Any(z => z.d.Max > 1))), w), rest.Count > 5 ? new[] { 280f, 340, 424 } : new[] { 206f, 260 });
		if (potions.Count > 0)
			Head("BeastTim", true, w => new Stock(potions.Select(q => Chance(q.d.Type, q.d, potions.Any(z => z.d.Max > 1))), w), new[] { 206f, 230 });
		// why anyone would hunt it
		var made = good.SelectMany(q => GuideData.AllUses(q.d.Type)).Where(t => ContentSamples.ItemsByType[t].createWall <= 0).Distinct().Take(24).ToList();
		if (made.Count > 0)
			Uses(made, "NeededFor");
		Anywhere();
		BeastTown(npc);
		int banner = Item.NPCtoBanner(s.BannerID());
		if (banner > 0 && Item.BannerToItem(banner) is > 0 and var flag)
		{
			int need = Math.Max(1, ItemID.Sets.KillsToBanner[flag]), seed = note++;
			string text = FargoGuide.T("BannerText", need, NPC.killCount[banner]), id = flag < ItemID.Count ? "Terraria/" + flag : ItemLoader.GetItem(flag).FullName;
			Head("Banner", w => new Fact(new Bit { i = id, t = new[] { text, text } }, seed, w), 206, 230, 270);
		}
		if (turn < 4 && Loose())
			return Beast(npc, turn + 1);
		// a resident lives where the player builds, his neighbours are told in another list
		foreach (string p in s.townNPC ? Enumerable.Empty<string>() : here.Take(2))
		{
			var near = Wild.Living(p).Where(n => n != npc && Lang.GetNPCNameValue(n) != name).OrderBy(n => (Harmless(n) ? 4 : 0) + rng.Next(6)).Take(10).ToList();
			// neighbours fill a page that is open anyway, they are not worth a page of their own
			if (near.Count > 2 && (pages.Count % 2 == 1 || Spare(424) > 250))
			{
				int seed = rng.Next(100);
				Head("=" + FargoGuide.T(IsEvent(p) ? "NearEvent" : "Near", p), true, w => Few(near, w, seed), new[] { 424f });
			}
		}
		Round(new[] { -npc }.Concat(loot.Select(q => q.d.Type).Take(8)).ToList(), here.Select(p => GuideData.Chapters.FindIndex(c => c.ev == 1 && c.Name == p)).Where(c => c >= 0).Select(c => (0, c)).Concat(s.townNPC ? new[] { (0, GuideData.Chapters.FindIndex(c => c.k == "g_home")), (global::FargoGuide.Lore.Page("modes"), -1) } : new[] { (0, GuideData.Chapters.FindIndex(c => c.k == "g_farm")), (global::FargoGuide.Lore.Page("sky"), -1) }));
		return End();
	}

	private static string Money(Item i) => Price.Words(i);

	/// <summary>One gold coin, two gold coins, five gold coins: Russian has a form for each.</summary>
	private static string Coin(string k, int n)
	{
		if (!FargoGuide.Russian)
			return k.ToLower();
		string root = k switch { "Platinum" => "платинов", "Gold" => "золот", "Silver" => "серебрян", _ => "медн" };
		return root + (n % 10 == 1 && n % 100 != 11 ? "ая" : n % 10 is > 1 and < 5 && n % 100 is < 11 or > 14 ? "ые" : "ых");
	}

	internal static string Coins(int v)
	{
		var l = new List<string>();
		foreach (var (k, n) in new[] { ("Platinum", 1000000), ("Gold", 10000), ("Silver", 100), ("Copper", 1) })
		{
			if (v / n > 0)
				l.Add(v / n + " " + Coin(k, v / n));
			v %= n;
		}
		return l.Count > 0 ? string.Join(" ", l.Take(2)) : "0";
	}

	/// <summary>Bunnies and birds are everywhere, those who are dangerous are more interesting.</summary>
	private static bool Harmless(int npc) => ContentSamples.NpcsByNetId[npc].lifeMax <= 5 || ContentSamples.NpcsByNetId[npc].damage == 0;

	/// <summary>As many creatures as fit into a part of the page.</summary>
	private static Herd Few(List<int> l, float w, int seed)
	{
		int n = Math.Min(l.Count, 8);
		var h = new Herd(l.Take(n), w, 210, seed);
		// somebody would stand alone on the last strip, and the place asked for him would be higher than a page
		while (h.H > 300 && n > 4)
			h = new Herd(l.Take(--n), w, 210, seed);
		return h;
	}

	/// <summary>Everybody who lives in one place and the best that can be got there.</summary>
	public static List<Page> Land(string place)
	{
		Start(Wild.Mood(place) ?? "contents");
		rng = new Random(place.Aggregate(3, (h, c) => unchecked(h * 31 + c)));
		(scrawl, theme0) = Belongings.At(Places.Key(place), theme);
		theme0 = theme0.OrderBy(_ => rng.Next()).ToList();
		left = new();
		facts = new();
		mobs = new();
		dense = true;
		supply = 0;
		if (Wild.Mood(place) == "g_build")
			Subject("caves");
		New(0);
		var h = new Heading(place, .68f, 3 + place.Length);
		Put(h, R(0, 16), 2);
		sheet.Mark(0, 0, Page.Width, h.H + 4);
		floor = h.H + 8;
		last = Vector2.Zero;
		var all = Wild.Living(place);
		if (Wild.View(place) != null)
		{
			// the bestiary paints the meteorite as an ordinary night: a burning one has to fly over it
			var photo = new Photo(place, Places.Key(place) == "Meteor" ? NPCID.MeteorHead : 0, 300, place.Length);
			Put(photo, R(20, 110), h.H + 12);
			sheet.Mark(0, h.H + 8, Page.Width, photo.H + 10);
			floor += photo.H + 10;
		}
		// everybody at once on the page beside it, nobody has to be looked for on the next one
		New(0);
		var order = all.OrderBy(_ => rng.Next()).ToList();
		void Seat(List<int> who, int page)
		{
			var herd = new Herd(who, 426, Page.Height - 4, rng.Next(100));
			pages[page].Blocks.Add((herd, 4, 0));
			herd.Occupy(pages[page].Sheet, 4, 0);
		}
		if (Herd.Kinds(order) is var kinds && kinds.Count > 15)
		{
			// a large company gets both pages of the next spread, as many on one as on the other
			New(0);
			New(0);
			Seat(kinds.Take((kinds.Count + 1) / 2).SelectMany(q => q).ToList(), 2);
			Seat(kinds.Skip((kinds.Count + 1) / 2).SelectMany(q => q).ToList(), 3);
		}
		else if (order.Count > 0)
			Seat(order, 1);
		foreach (var c in GuideData.Chapters.Where(c => c.ev == 0 && Progress.Unlocked(c.Index) && c.b.Any(b => !b.Mini && Wild.Places(b.Type).Contains(place))))
			Place(w => new Lair(c.Index, w, note++, 150), 170, 190, 206);
		LandFacts(place);
		// what lies here is shown already
		var there = Places.Key(place) is { } key ? Places.Found(key, "world").Append(Places.Count(key)?.item ?? 0).ToHashSet() : new();
		var best = all.SelectMany(n => Progress.Loot(n).Select(d => (n, d))).Where(q => !there.Contains(q.d.Type) && !Brewed(q.d)).Where(q => GuideData.ByType.ContainsKey(q.d.Type) || GuideData.UsedIn(q.d.Type).Any(GuideData.ByType.ContainsKey)).DistinctBy(q => q.d.Type).Take(36).ToList();
		if (best.Count > 0)
			Handful(best.Select(q => (new[] { q.d.Type }, FargoGuide.T("DropsFrom", Lang.GetNPCNameValue(q.n), Pct(q.d.Rate)))).ToList(), 48, "UsefulHere");
		if (Places.Key(place) == "Meteor" && seen.Add("Pen/d_meteorite_crater"))
			Tuck(w => new Sketch("Pen/d_meteorite_crater", w, w * .9f), new[] { 150f, 180, 206 });
		Round(new[] { int.MinValue }.Concat(all.Select(n => -n)).Concat(best.Select(q => q.d.Type)).ToList(), OnwardFrom(place));
		return End();
	}

	/// <summary>All places with their creatures.</summary>
	public static List<Page> Lands()
	{
		Start("contents");
		New(0);
		var h = new Heading(FargoGuide.T("Creatures"), .70f, 9);
		Put(h, 14, 0);
		sheet.Mark(0, 0, Page.Width, h.H + 4);
		floor = h.H + 8;
		last = Vector2.Zero;
		Place(w => new TextBlock(FargoGuide.T("CreaturesText"), .90f, Book.Ink, w), 340, 400, 430);
		foreach (string p in Wild.Names)
		{
			int seed = note++;
			var l = Wild.Living(p);
			// a face that belongs only to this place, if there is one
			int face = l.OrderBy(n => Wild.Places(n).Count).ThenBy(n => Book.Long(n) != null).First();
			Place(w => new Way(p, Wild.Page(p), face, seed, w, .92f, FargoGuide.T("Live", l.Count)), 190, 206, 212);
		}
		// the last two pages carry about the same
		if (pages.Count % 2 == 1)
			New();
		Share(pages[^2], pages[^1]);
		return End();
	}
}
