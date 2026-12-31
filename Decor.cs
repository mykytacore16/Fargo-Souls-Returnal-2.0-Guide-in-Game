using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace FargoGuide;

/// <summary>What a drawing is by its nature: whether it may lie askew, and which others look like it.</summary>
internal static class Nature
{
	private static readonly (string family, string words)[] families =
	{
		("acorn", "acorn"), ("crown", "crown coronet cresset circlet tiara ermine"), ("helmet", "helm helmet armet barbute bascinet sallet visor bevor kettle_hat"), ("shield", "shield escutcheon"),
		("lion", "lion leopard panther jaguar tiger lynx mountain_cat"), ("cat", "cat_ siamese"), ("dog", "dog wolf fox jackal enfield"), ("dragon", "dragon wyvern basilisk cockatrice lindworm hydra"),
		("serpent", "serpent snake cobra viper"), ("horse", "horse unicorn pegasus"), ("griffin", "griffin gryphon opinicus"), ("deer", "stag deer hind buck fawn elk moose caribou reindeer antelope antlers"),
		("bird", "eagle falcon raven crow owl dove robin martlet heron stork crane ibis egret swan duck goose pelican parrot toucan bluebird cardinal grackle woodpecker condor albatross popinjay lyrebird hummingbird flamingo snowbird ostrich penguin rooster phoenix pheon bird"),
		("bat", "bat"), ("bee", "bee bumblebee hornet wasp hive honeycomb"), ("beetle", "beetle scarab weevil cockroach bedbug firefly tumble_bug ladybug cicada tick louse flea"), ("fly", "fly gadfly anopheles moth butterfly dragonfly"),
		("fish", "fish bass carp cod trout salmon perch pike eel flounder shark sawfish"), ("whale", "whale dolphin porpoise narwhal walrus sea_cow sea_lion otter"), ("shell", "shell conch whelk nautilus ammonite escallop scallop snail"),
		("squid", "squid octopus cuttlefish devilfish"), ("crab", "crab lobster shrimp scorpion spider tarantula"), ("sword", "sword sabre rapier scimitar dagger stiletto poniard dirk seax knife knives"), ("axe", "axe ax hatchet tomahawk adze"),
		("spear", "spear lance javelin glaive pheon arrowhead arrow"), ("hammer", "hammer mace club"), ("gun", "rifle shotgun revolver blunderbuss submachine"), ("cup", "cup goblet flagon tankard flask carafe phial beaker chalice"), ("pot", "cauldron pot teapot tub"),
		("rose", "rose peony poppy"), ("flower", "daffodil tulip daisy lily iris orchid sunflower chrysanthemum amaryllis passionflower hibiscus foxglove buttercup poinsettia clover thistle belladonna"), ("tree", "tree oak pine evergreen banana"),
		("leaf", "leaf fern"), ("mushroom", "mushroom toadstool puffball morel fungus"), ("bear", "bear"), ("boar", "boar pig hog warthog"), ("goat", "goat ram musimon"), ("bull", "bull ox"), ("rodent", "mouse mole squirrel chipmunk hedgehog hare rabbit raccoon badger bunny"),
		("frog", "frog toad tadpole axolotl hellbender mud_puppy"), ("lizard", "lizard gecko gekko iguana chameleon skink tortoise turtle"), ("skull", "skull crossbones skeleton mandible rib_cage spine bone"), ("gear", "gear cogwheel sprocket wheel"),
		("ship", "ship frigate sloop schooner clipper galleon lymphad submarine"), ("castle", "castle tower bartizan rook"), ("gate", "portcullis gate"), ("column", "column temple theseum pillar order_"), ("star", "star sun moon crescent saturn"), ("wings", "wings"), ("claw", "claw fang tusk tooth"),
		("candle", "candle candelabrum chandalier lantern lamp"), ("bell", "bell"), ("horn", "horn"), ("anchor", "anchor"), ("ring", "ring torc"),
	};
	private static readonly Dictionary<string, string> memo = new();

	/// <summary>Things of one family look alike: two of them side by side are like the result of a search.</summary>
	public static string Family(string name)
	{
		if (memo.TryGetValue(name, out var f))
			return f;
		string n = name[(name.LastIndexOf('/') + 1)..];
		if (n.StartsWith("d_"))
			n = n[2..];
		string own = "_" + n + "_";
		foreach (var (family, words) in families)
			foreach (string w in words.Split(' '))
				if (w.EndsWith('_') ? own.Contains("_" + w) : own.Contains("_" + w + "_") || own.Contains(w + "_") && w.Length > 3 || own.Contains("_" + w) && w.Length > 4)
					return memo[name] = family;
		return memo[name] = n;
	}

	private static readonly HashSet<string> lying = "sword axe spear hammer gun fish leaf feather skull claw ring horn anchor shell squid whale".Split(' ').ToHashSet();
	private static readonly string[] flat = { "feather", "key", "wrench", "screw", "nails", "saw", "sickle", "scythe", "pitchfork", "shovel", "rake", "broom", "chisel", "forceps", "nippers", "scissors", "pestle", "hook", "staff", "bone", "rope", "chain", "scroll", "awl", "tongs", "pickaxe", "wand", "arrow", "oar", "torch" };

	/// <summary>How far a drawing may be turned: a sword lies as it fell, a tree only leans a little. It is never quite straight.</summary>
	public static float Turn(string name, Random r)
	{
		bool lies = lying.Contains(Family(name)) || flat.Any(name.Contains);
		var (lo, hi) = lies ? (.14f, .52f) : (.025f, .085f);
		return (lo + (hi - lo) * (float)r.NextDouble()) * (r.Next(2) == 0 ? 1 : -1);
	}
}

/// <summary>An attempt that did not work out: the first strokes of a drawing, small and pale, struck out.</summary>
internal class Attempt : Block
{
	private readonly Quill.Drawn part;
	private readonly Book.Pose pose;
	private readonly int seed;
	private readonly bool struck;
	public Attempt(string name, float size, int seed)
	{
		this.seed = seed;
		var d = Book.Inked(name);
		(W, H) = d.A > 1 ? (size, size / d.A) : (size * d.A, size);
		int n = Math.Clamp(d.S.Length / 4, 2, 9);
		// the outline is begun first, the rest was never drawn
		part = new Quill.Drawn { A = d.A, Axis = d.Axis, Rings = d.Rings, S = d.S.OrderByDescending(s => s.x.Length * s.w).Take(n).Select((s, i) => i % 3 == 2 ? new Quill.Stroke { w = s.w, x = s.x.Take(s.x.Length * 2 / 3 + 2).ToArray(), y = s.y.Take(s.x.Length * 2 / 3 + 2).ToArray() } : s).ToArray() };
		pose = new Book.Pose("?" + name, W, H, seed % 2 == 0, seed, 1, 1.1f, (seed % 7 - 3) * .05f);
		struck = seed % 3 != 0;
	}
	public override void Soon() => Book.SketchedSoon(pose, part);
	public override void Draw(float x, float y)
	{
		Book.Sketched(pose, x, y, Book.Nib * .55f, part);
		if (!struck)
			return;
		for (int i = 0; i < 2; i++)
			Book.Line(new[] { new Vector2(x - 4 + i * 6, y + H * (.78f + i * .1f)), new Vector2(x + W * .5f, y + H * (.46f + i * .08f)), new Vector2(x + W + 5, y + H * (.14f + i * .12f)) }, Book.Nib * .6f, 1.3f, seed + i, 1.2f);
	}
}

/// <summary>What is free on a page, counted so that any rectangle can be asked at once.</summary>
internal class Map
{
	private readonly int[,] sum;
	private readonly int w, h;
	private readonly float c;
	public Map(bool[,] used, float cell)
	{
		(w, h, c) = (used.GetLength(0), used.GetLength(1), cell);
		sum = new int[w + 1, h + 1];
		for (int x = 0; x < w; x++)
			for (int y = 0, col = 0; y < h; y++)
			{
				if (used[x, y])
					col++;
				sum[x + 1, y + 1] = sum[x, y + 1] + col;
			}
	}
	/// <summary>Nothing is written in the rectangle. What lies outside of the writing counts as free.</summary>
	public bool Free(float x, float y, float rw, float rh)
	{
		int x0 = Math.Clamp((int)MathF.Floor(x / c), 0, w), y0 = Math.Clamp((int)MathF.Floor(y / c), 0, h), x1 = Math.Clamp((int)MathF.Ceiling((x + rw) / c), 0, w), y1 = Math.Clamp((int)MathF.Ceiling((y + rh) / c), 0, h);
		return sum[x1, y1] - sum[x0, y1] - sum[x1, y0] + sum[x0, y0] == 0;
	}
	public float Share => 1 - sum[w, h] / (float)(w * h);
}

internal static partial class Pages
{
	/// <summary>Drawings and facts of this chapter that are not on any page yet. Each of them is used once.</summary>
	private static HashSet<string> seen = new();
	private static List<string> left = new();
	private static List<Bit> facts = new();
	/// <summary>The page where the spoils of the boss begin.</summary>
	private static int spoils;
	/// <summary>On which spread a drawing was used, and which one is being decorated.</summary>
	private static readonly Dictionary<string, int> when = new();
	private static int turnOf;
	/// <summary>Drawings on the subject of the chapter.</summary>
	private static List<string> theme0 = new();
	private static List<int> mobs = new();
	private static bool fill = true;
	/// <summary>Drawings of the kinds of things that are described in the chapter: they help out when its own subjects are used up.</summary>
	private static List<string> topics = new();

	/// <summary>How often a family was already drawn in this chapter, and small marks that were used.</summary>
	private static readonly Dictionary<string, int> kin = new();
	private static readonly HashSet<string> small = new();

	/// <summary>
	/// What is left of the paper. First come things worth reading, then a few drawings by a budget: one that leads the eye,
	/// perhaps a smaller one, and a handful of tiny ones close together. The rest of the paper stays clean.
	/// </summary>
	private static void Fill()
	{
		if (!fill)
			return;
		kin.Clear();
		uses.Clear();
		small.Clear();
		foreach (var p in pages)
			p.Sheet.GiveBack();
		Tell();
		(waiting, bare) = (0, pages);
		// a page of the handbook speaks of many things in passing: its own subjects come again rather than a shark on the page about money
		topics = kinds && !theme.StartsWith("g_") ? pages.SelectMany(p => p.Blocks).SelectMany(q => q.b.Topics).Distinct().SelectMany(Art.Topic).Distinct().OrderBy(_ => rng.Next()).ToList() : new();
		// the first spreads are drawn at once, the others one by one while the reader looks at them
		Finish(Studio.Now ? 999 : 1);
	}

	private static int waiting;
	private static List<Page> bare;
	/// <summary>Drawings are put on the pages up to this spread. They are always made in the same order, so the chapter looks the same every time.</summary>
	/// <param name="most">How many spreads may be done now.</param>
	internal static void Finish(int spread, int most = 999)
	{
		if (bare == null)
			return;
		var pages = bare;
		for (; waiting <= spread && waiting * 2 < pages.Count && most > 0; waiting++, most--)
		{
			int s = waiting * 2;
			turnOf = waiting;
			var both = Enumerable.Range(s, Math.Min(2, pages.Count - s)).Where(i => i > 0 || pages[0].Blocks.Count > 0).OrderByDescending(i => pages[i].Sheet.Map().Share).ToList();
			var here = new HashSet<string>();
			for (int i = 0; i < both.Count; i++)
				Decorate(pages[both[i]], both[i] % 2 == 0, i == 0, here);
		}
		if (waiting * 2 >= pages.Count)
			bare = null;
	}

	/// <summary>Creatures of the place and short facts in the largest holes of the chapter.</summary>
	private static void Tell()
	{
		int shots = 0;
		var open = pages.Where((p, i) => i > 0 || p.Blocks.Count > 0).ToList();
		var told = new Dictionary<Page, int>();
		static float Worth((float x, float y, float w, float h) q) => Math.Min(q.w, q.h) * MathF.Sqrt(Math.Max(q.w, q.h));
		while (open.Count > 0 && (mobs.Count > 0 || facts.Count > 0))
		{
			var page = open.MaxBy(p => Worth(p.Sheet.Hole()));
			var (hx, hy, hw, hh) = page.Sheet.Hole();
			hw -= 8;
			hh -= 8;
			Block b = null;
			int had = told.GetValueOrDefault(page);
			if (had < 3 && hw >= 128 && hh >= 40)
			{
				if (hw >= 170 && hh >= 130 && mobs.Count > 0 && shots < 5 && had == 0 && mobs.FindIndex(m => Wild.Places(m).Any(p => Wild.View(p) != null)) is >= 0 and var who)
				{
					string at = Wild.Places(mobs[who]).First(p => Wild.View(p) != null);
					var photo = new Photo(at, mobs[who], Math.Min(Math.Min(hw - 6, (hh - 64) / .565f + 14), R(200, 250)), rng.Next(100), named: true);
					if (photo.H <= hh)
					{
						b = photo;
						mobs.RemoveAt(who);
						shots++;
						had++;
					}
				}
				if (b == null && mobs.Count > 0 && had == 0 && hw >= 200 && hh >= 64 && mobs.FindIndex(m => new Creature(m, 0, Math.Min(hw, 250)).H <= hh) is >= 0 and var beast)
				{
					b = new Creature(mobs[beast], rng.Next(100), Math.Min(hw, 250));
					mobs.RemoveAt(beast);
				}
				if (b == null && facts.Count > 0)
				{
					float w = Math.Min(hw, hw > 260 ? 230 : 250);
					// what drops from the boss is told only where its spoils are, there it goes first
					bool late = pages.IndexOf(page) >= spoils;
					bool Room(Bit q) => new Fact(q, 0, w) is var f && f.H <= hh && f.W <= hw;
					int i = late ? facts.FindIndex(q => q.a > 0 && Room(q)) : -1;
					if (i < 0)
						i = facts.FindIndex(q => q.a == 0 && Room(q));
					if (i >= 0)
					{
						b = new Fact(facts[i], rng.Next(100), w);
						facts.RemoveAt(i);
					}
				}
			}
			if (b == null)
			{
				open.Remove(page);
				continue;
			}
			told[page] = had + 1;
			float x = hx + 4 + R(0, Math.Min(40, Math.Max(0, hw - b.W))), y = hy + 4 + R(0, Math.Min(24, Math.Max(0, hh - b.H)));
			page.Blocks.Add((b, x, y));
			page.Sheet.Mark(x - 5, y - 4, b.W + 10, b.H + 9);
		}
	}

	/// <param name="outer">The free edge of the paper is at the left.</param>
	/// <param name="main">This page of the spread gets the whole budget, the other one a part of it.</param>
	private static void Decorate(Page page, bool outer, bool main, HashSet<string> spread)
	{
		var sheet = page.Sheet;
		float share = sheet.Map().Share;
		bool blank = page.Blocks.All(q => q.b is Backdrop or Edge or Link);
		var drawn = new List<(float x, float y, float w, float h, string name)>();
		var here = page.Blocks.SelectMany(q => q.b.Things).Concat(about).ToHashSet();
		float luck = R(0, 1);
		// how much is drawn depends on how much paper is left
		int large = blank || share > .42f && main || share > .52f ? 1 : 0, medium = blank ? 1 : share > .30f ? main || luck < .6f ? 1 : 0 : share > .17f && luck < .62f ? 1 : 0, groups = blank ? 1 : share > .14f && luck > (main ? .10f : .34f) ? 1 : 0;
		if (large == 1 && !Draw(R(196, blank ? 312 : 268), 150))
			medium = Math.Max(medium, 1) + (share > .5f ? 1 : 0);
		for (int i = 0; i < medium; i++)
			Draw(R(94, 148), 72);
		// a really large hole would look forgotten
		for (int i = 0; i < 2 && !blank; i++)
		{
			var (_, _, hw, hh) = sheet.Hole();
			if (Math.Min(hw, hh) < 168 || hw * hh < 43000 || !Draw(Math.Min(hw, hh) * R(.62f, .84f), 92))
				break;
		}
		// no roomy page is left without anything drawn, whatever the dice said
		if (drawn.Count == 0 && share > .32f && !Draw(R(130, 200), 60) && groups == 0)
			groups = 1;
		for (int i = 0; i < groups; i++)
			Bunch();
		Leftovers();
		Patch();

		bool Draw(float size, float least)
		{
			for (; size >= least; size *= .86f)
				for (int t = 0; t < 5; t++)
				{
					string name = Choose(here, spread, t);
					if (name == null)
						return false;
					var b = new Sketch(name, size, size, rng.Next(1000), size > 150 || rng.Next(3) > 0 ? 1 : .4f, Nature.Turn(name, rng));
					if (Seat(b.W, b.H, 6, 220, true) is not { } at)
						continue;
					var topic = Art.Real.GetValueOrDefault(name) is { } r && r.Overlaps(here) ? r : null;
					b.Topic = topic;
					b.Pale = topic == null;
					seen.Add(name);
					when[name] = turnOf;
					uses[name] = uses.GetValueOrDefault(name) + 1;
					spread.Add(Nature.Family(name));
					kin[Nature.Family(name)] = kin.GetValueOrDefault(Nature.Family(name)) + 1;
					page.Blocks.Add((b, at.X, at.Y));
					sheet.Mark(at.X - 5, at.Y - 4, b.W + 10, b.H + 9);
					drawn.Add((at.X, at.Y, b.W, b.H, name));
					if (topic != null)
						Point(page, b, at, topic);
					return true;
				}
			return false;
		}

		// a free seat: any one will do, better one at the outer edge that does not line up with the others
		Vector2? Seat(float w, float h, float pad, int tries, bool over)
		{
			var map = sheet.Map();
			Vector2? best = null;
			float top = -1;
			float x0 = outer && over ? -12 : 2, x1 = Page.Width - w + (!outer && over ? 12 : -2), y0 = over ? -8 : 0, y1 = Page.Height - h - 2;
			if (x1 < x0 || y1 < y0)
				return null;
			for (int t = 0; t < tries; t++)
			{
				float x = R(x0, x1), y = R(y0, y1);
				if (!map.Free(x - pad, y - pad, w + pad * 2, h + pad * 2))
					continue;
				float cx = x + w / 2, cy = y + h / 2, v = R(0, 1) + .30f * (outer ? 1 - cx / Page.Width : cx / Page.Width) - .18f * Math.Max(0, cy / Page.Height - .6f);
				foreach (var d in drawn)
					if (Math.Abs(d.x + d.w / 2 - cx) < 26 || Math.Abs(d.y + d.h / 2 - cy) < 26 || Math.Abs(d.y + d.h - y - h) < 14)
						v -= .5f;
				if (v > top)
					(top, best) = (v, new Vector2(x, y));
			}
			return best;
		}

		// tiny ones come in a bunch, close to something, as if they were drawn while thinking
		void Bunch()
		{
			var kinds = Doodle.Of(scrawl).Where(k => !small.Contains(k)).OrderBy(_ => rng.Next()).ToList();
			if (kinds.Count < 2)
				return;
			var map = sheet.Map();
			for (int t = 0; t < 46; t++)
			{
				int n = rng.Next(5) == 0 ? 1 : rng.Next(2, 4);
				float size = R(40, 62);
				Vector2 at;
				if (drawn.Count > 0 && rng.Next(2) == 0)
				{
					var d = drawn[rng.Next(drawn.Count)];
					float a = R(0, MathF.Tau);
					at = new Vector2(d.x + d.w / 2 + MathF.Cos(a) * (d.w / 2 + size * .7f), d.y + d.h / 2 + MathF.Sin(a) * (d.h / 2 + size * .7f));
				}
				else
					at = new Vector2(rng.Next(3) == 0 ? R(20, Page.Width - 20) : outer ? R(16, 110) : Page.Width - R(16, 110), R(20, Page.Height - 26));
				var put = new List<(Doodle b, float x, float y)>();
				float turn = R(0, MathF.Tau);
				for (int i = 0; i < n; i++)
				{
					float z = size * (i == 0 ? 1 : i == 1 ? R(.66f, .8f) : R(.5f, .62f));
					var b = new Doodle(kinds[i % kinds.Count], z, rng.Next(1000));
					for (int q = 0; q < 9; q++)
					{
						float a = turn + i * 1.9f + R(-.5f, .5f), far = i == 0 ? 0 : size * .5f + z * .5f + R(3, 12);
						float x = at.X + MathF.Cos(a) * far - b.W / 2, y = at.Y + MathF.Sin(a) * far - b.H / 2;
						if (x < (outer ? -10 : 2) || x + b.W > Page.Width + (outer ? -2 : 10) || y < -4 || y + b.H > Page.Height - 2 || !map.Free(x - 4, y - 4, b.W + 8, b.H + 8) || put.Any(o => x < o.x + o.b.W + 2 && o.x < x + b.W + 2 && y < o.y + o.b.H + 2 && o.y < y + b.H + 2))
							continue;
						put.Add((b, x, y));
						break;
					}
				}
				if (put.Count < Math.Min(n, t < 24 ? 3 : 1))
					continue;
				foreach (var (b, x, y) in put)
				{
					page.Blocks.Add((b, x, y));
					sheet.Mark(x - 3, y - 3, b.W + 6, b.H + 6);
				}
				for (int i = 0; i < n; i++)
					small.Add(kinds[i % kinds.Count]);
				return;
			}
		}

		// what still looks forgotten gets a drawing that was seen before: it may come again, it only has to suit this page
		void Patch()
		{
			for (int n = 0; n < 4; n++)
			{
				var (hx, hy, hw, hh) = sheet.Hole();
				// a wide and low strip under a table looks as forgotten as a square: a row of little drawings goes there
				bool strip = Math.Min(hw, hh) < 96;
				if (Math.Min(hw, hh) < 68 || hw * hh < (strip ? 19000 : 20000))
					return;
				float most = n == 0 && drawn.All(d => d.w * d.h < 24000) ? R(176, 236) : R(96, 146);
				Sketch b = null;
				string name = null;
				foreach (string q in Again(page, here, spread).Take(5))
				{
					b = new Sketch(q, Math.Min(hw - 16, most * 1.25f), Math.Min(hh - (strip ? 8 : 14), most), rng.Next(1000), 1, Nature.Turn(q, rng));
					// a thin thing in a wide place would stay a small mark
					if (b.W <= hw - 8 && b.H <= hh - 6 && b.W * b.H > (strip ? 2600 : 4600))
					{
						name = q;
						break;
					}
				}
				if (name == null)
					return;
				float free = hw - b.W - 8, side = R(0, 1) * .45f, x = hx + 4 + free * (outer ? side : 1 - side), y = hy + 3 + (hh - b.H - 6) * R(.25f, .85f);
				var topic = Art.Real.GetValueOrDefault(name) is { } r && r.Overlaps(here) ? r : null;
				(b.Topic, b.Pale) = (topic, topic == null);
				seen.Add(name);
				when[name] = turnOf;
				uses[name] = uses.GetValueOrDefault(name) + 1;
				spread.Add(Nature.Family(name));
				page.Blocks.Add((b, x, y));
				sheet.Mark(x - 7, y - 6, b.W + 14, b.H + 13);
				drawn.Add((x, y, b.W, b.H, name));
				if (topic != null)
					Point(page, b, new Vector2(x, y), topic);
			}
		}

		// traces of a hand at work: a false start, a word struck out, a ring of a cup, drops of ink
		void Leftovers()
		{
			float q = R(0, 1);
			if (q < .24f && drawn.Count > 0)
			{
				string name = drawn[0].name;
				if (Book.Inked(name) == null)
					return;
				var b = new Attempt(name, R(52, 84), rng.Next(1000));
				if (Seat(b.W, b.H, 5, 90, false) is { } at)
				{
					page.Blocks.Add((b, at.X, at.Y));
					sheet.Mark(at.X - 4, at.Y - 4, b.W + 8, b.H + 8);
				}
			}
			else if (q < .34f)
				page.Blocks.Insert(Math.Min(1, page.Blocks.Count), (new Trace(0, R(88, 124), rng.Next(100)), outer ? R(-20, 10) : Page.Width - R(80, 110), R(30, 330)));
			else if (q < .48f && Seat(34, 34, 5, 60, true) is { } k)
				page.Blocks.Add((new Trace(1, R(18, 46), rng.Next(100)), k.X, k.Y));
		}
	}

	/// <summary>How often a drawing already stands in this chapter.</summary>
	private static readonly Dictionary<string, int> uses = new();
	private static readonly Dictionary<string, string[]> alike = new();

	/// <summary>Drawings of real things of one kind: guns for a page about guns.</summary>
	private static string[] Alike(string kind) => alike.TryGetValue(kind, out var l) ? l : alike[kind] = Art.Real.Where(q => Art.Has(q.Key) && q.Value.Any(t => t > 0 && Kinds.Of(t) == kind)).Select(q => q.Key).Concat(Art.Topic(kind).Where(Art.Has)).Distinct().ToArray();

	/// <summary>
	/// Drawings for an empty place, the best first. They may have been used already: what is mentioned on the page comes before the boss himself,
	/// then things of the same kind and class, then the subject of the chapter. The rarely used ones go first, and nothing comes back on the next spread.
	/// </summary>
	private static List<string> Again(Page page, HashSet<int> here, HashSet<string> spread)
	{
		var pool = new Dictionary<string, float>();
		void Add(IEnumerable<string> l, float rank)
		{
			foreach (string n in l)
				if (!pool.ContainsKey(n) && Art.Has(n) && !spread.Contains(Nature.Family(n)) && !(when.TryGetValue(n, out int at) && turnOf - at < 2))
					pool[n] = rank + uses.GetValueOrDefault(n) * 1.25f + (float)rng.NextDouble();
		}
		Add(Art.Real.Where(q => q.Value.Overlaps(here)).Select(q => q.Key), 0);
		Add(left, .7f);
		if (kinds)
		{
			foreach (string k in page.Blocks.SelectMany(q => q.b.Topics).Distinct().ToList())
				Add(Alike(k), theme.StartsWith("g_") ? 4 : 1);
			if (Book.Class != null)
				Add(Art.Topic(Book.Class), 1.3f);
		}
		Add(theme0, 1.5f);
		if (kinds)
			Add(topics, 5);
		return pool.OrderBy(q => q.Value).Select(q => q.Key).ToList();
	}

	/// <summary>
	/// A drawing for this page: of a real thing that is mentioned right here, a trout next to the trout,
	/// then the boss itself, then things of the same kind, then the subject of the chapter. In a long chapter the subjects run out, then things of the class help, and after them drawings that were seen many pages ago.
	/// </summary>
	private static string Choose(HashSet<int> here, HashSet<string> spread, int skip)
	{
		bool Fits(string n, int most) => !seen.Contains(n) && Art.Has(n) && !spread.Contains(Nature.Family(n)) && kin.GetValueOrDefault(Nature.Family(n)) < most;
		var real = Art.Real.Where(q => q.Value.Overlaps(here) && Fits(q.Key, 3)).Select(q => q.Key).ToList();
		foreach (var list in new[] { real, left.Where(n => !seen.Contains(n)).ToList(), theme0.Where(n => Fits(n, 2)).ToList(), kinds ? topics.Where(n => Fits(n, 1)).ToList() : new(),
			kinds && Book.Class != null ? Art.Topic(Book.Class).Where(n => Fits(n, 4)).ToList() : new(), kinds ? when.Where(q => turnOf - q.Value > 4 && !spread.Contains(Nature.Family(q.Key))).OrderBy(q => q.Value).Select(q => q.Key).ToList() : new() })
		{
			if (skip < list.Count)
				return list == real ? list[rng.Next(list.Count)] : list[skip];
			skip -= list.Count;
		}
		return null;
	}

	/// <summary>An arrow from the drawing to the very thing it shows, if nothing stands between them.</summary>
	private static void Point(Page page, Sketch b, Vector2 at, HashSet<int> same)
	{
		if (page.Blocks.Any(q => q.b is Link))
			return;
		foreach (var (q, qx, qy) in page.Blocks.ToList())
			// strips of ground begin with their title: an arrow would point at the word and not at the animal
			if (q is not Sketch && !q.Open && q.Things.Where(same.Contains).Select(q.Seat).FirstOrDefault(v => v != null) is { } spot)
			{
				Vector2 from = new(at.X + b.W / 2, at.Y + b.H / 2), to = new(qx + spot.X, qy + spot.Y), d = to - from;
				// it begins outside of the drawing, wherever it goes
				float len = d.Length(), out0 = len * Math.Min(b.W / 2 / Math.Max(1, Math.Abs(d.X)), b.H / 2 / Math.Max(1, Math.Abs(d.Y))) + 6;
				// never across somebody's words: only the picture at the head of the note may be touched
				bool clear = Enumerable.Range(0, 24).Select(i => Vector2.Lerp(from + d / len * out0, to - d / len * 34, i / 23f)).All(o =>
					page.Blocks.All(z => z.b == b || z.b is Edge or Backdrop or Link or Flow || o.X < z.x - 3 || o.X > z.x + z.b.W + 3 || o.Y < z.y - 3 || o.Y > z.y + z.b.H + 3 || z.b == q && Vector2.Distance(o, to) < 46));
				if (clear && len > out0 + 52 && len < 230)
				{
					Vector2 a = from + d / len * out0, e = to - d / len * 34;
					page.Blocks.Add((new Link(a, e, rng.Next(100)), 0, 0));
					for (int i = 0; i <= 12; i++)
						page.Sheet.Mark(MathHelper.Lerp(a.X, e.X, i / 12f) - 6, MathHelper.Lerp(a.Y, e.Y, i / 12f) - 6, 12, 12);
				}
				return;
			}
	}

	private static void Fight(Chapter c)
	{
		if (c.fight == null)
			return;
		// "Eternity:" at the beginning of every step is tiring, a mark at the number says the same
		int only = c.fight.Count(q => global::FargoGuide.Step.Eternal(q.Text)), mark = only < 3 ? 0 : only == c.fight.Count ? 1 : 2;
		for (int i = 0; i < c.fight.Count; i++)
		{
			int n = i;
			Block Make(float w) => n > 0 || mark == 0 ? new Step(c.fight[n], n + 1, w, mark) : new Pile(new Block[] { new Legend(mark, w), new Step(c.fight[n], n + 1, w, mark) }, 4);
			if (i == 0)
				Head("Fight", Make, 270, 330, 430);
			else
			{
				// a later step never begins above an earlier one
				floor = Math.Max(floor, last.Y);
				Place(Make, 210, 260, 320, 430);
			}
		}
		InOrder();
	}

	private static void Data(Chapter c)
	{
		int n = 0;
		foreach (var b in c.b.Where(b => !b.Mini && b.Type > 0))
		{
			// the Twins are two creatures with different numbers
			foreach (int t in b.Type == Terraria.ID.NPCID.Spazmatism ? new[] { Terraria.ID.NPCID.Retinazer, (int)Terraria.ID.NPCID.Spazmatism } : new[] { b.Type })
			{
				Block Make(float w) => new Numbers(t, w);
				if (n++ == 0)
					Head("Numbers", Make, 200, 230, 270);
				else
					Place(Make, 200, 230, 270);
			}
			Limbs(b.Type, true);
		}
	}

	/// <summary>The page with two steps at new places, everything that stood below them moved down. Null when it does not fit.</summary>
	private static List<(Block b, float x, float y)> Pushed(List<(Block b, float x, float y)> l, int one, int two, (float x, float y) left, (float x, float y) right)
	{
		var n = l.ToList();
		n[one] = (l[one].b, left.x, left.y);
		n[two] = (l[two].b, right.x, right.y);
		bool Solid(int i) => n[i].b is not (Backdrop or Edge or Link);
		for (int turn = 0; turn < 40; turn++)
		{
			bool clean = true;
			for (int i = 0; i < n.Count && clean; i++)
				for (int j = 0; j < n.Count && clean; j++)
				{
					if (i == j || !Solid(i) || !Solid(j) || n[j].y < n[i].y || n[j].y == n[i].y && j < i)
						continue;
					if (n[i].x + n[i].b.W < n[j].x - 2 || n[j].x + n[j].b.W < n[i].x - 2 || n[i].y + n[i].b.H < n[j].y - 1)
						continue;
					// the two steps themselves stay where they are
					if (j == one || j == two)
						return null;
					n[j] = (n[j].b, n[j].x, n[i].y + n[i].b.H + 6);
					clean = false;
				}
			if (clean)
				return Enumerable.Range(0, n.Count).All(i => !Solid(i) || n[i].x > -4 && n[i].x + n[i].b.W < Page.Width + 6 && n[i].y + n[i].b.H <= Page.Height) ? n : null;
		}
		return null;
	}

	/// <summary>Of two steps beside each other the earlier one stands at the left: nobody reads seven before six.</summary>
	private static void InOrder()
	{
		foreach (var p in pages)
		{
			var l = p.Blocks;
			// words that flow around a portrait know their places only once
			if (l.Any(q => q.b is Flow or Drawing))
				continue;
			bool moved = false;
			for (int t = 0; t < 4; t++)
				for (int a = 0; a < l.Count; a++)
					for (int b = 0; b < l.Count; b++)
					{
						if (l[a].b is not Step one || l[b].b is not Step two || one.Number >= two.Number || l[b].x >= l[a].x || Math.Abs(l[a].y - l[b].y) > Math.Min(one.H, two.H) * .7f)
							continue;
						// they change places: the left one begins where the other began, the right one ends where the other ended
						(float x, float y) left = (l[b].x, l[b].y), right = (l[a].x + one.W - two.W, l[a].y);
						bool Free(Block q, float x, float y) => x > -4 && x + q.W < Page.Width + 6 && y + q.H <= Page.Height && l.All(o => o.b == one || o.b == two || o.b is Backdrop or Edge or Link || x + q.W < o.x - 2 || o.x + o.b.W < x - 2 || y + q.H < o.y - 1 || o.y + o.b.H < y - 1);
						if (left.x + one.W > right.x - 2)
							continue;
						// when the heights do not fit, only the columns change
						if (!Free(one, left.x, left.y) || !Free(two, right.x, right.y))
							(left.y, right.y) = (right.y, left.y);
						if (!Free(one, left.x, left.y) || !Free(two, right.x, right.y))
						{
							// what stands below gives way when the page is long enough
							(left.y, right.y) = (l[b].y, l[a].y);
							if (Pushed(l, a, b, left, right) is not { } made)
								continue;
							for (int i = 0; i < l.Count; i++)
								l[i] = made[i];
							moved = true;
							continue;
						}
						l[a] = (one, left.x, left.y);
						l[b] = (two, right.x, right.y);
						moved = true;
					}
			if (!moved)
				continue;
			p.Sheet.Forget(l);
		}
	}
}
