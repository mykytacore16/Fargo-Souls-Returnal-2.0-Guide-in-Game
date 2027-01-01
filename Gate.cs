using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;

namespace FargoGuide;

/// <summary>
/// What has to be done before a thing can be had: an event or a boss that the reader may have passed by.
/// Spectre Boots fit the first fights already, but somebody has to beat the goblins first.
/// </summary>
internal static class Gate
{
	/// <summary>Who sells things only after a victory.</summary>
	private static readonly Dictionary<int, string> trader = new()
	{
		[NPCID.GoblinTinkerer] = "ev_goblin", [NPCID.Pirate] = "ev_pirate", [NPCID.SantaClaus] = "ev_legion", [NPCID.WitchDoctor] = "bee",
		[NPCID.Mechanic] = "skel", [NPCID.Clothier] = "skel", [NPCID.Cyborg] = "plant",
	};
	private static readonly List<string> none = new();
	private static readonly Dictionary<int, string> owner = new();
	private static readonly Dictionary<int, List<string>> memo = new();
	private static readonly HashSet<int> busy = new(), locked = new();
	private static HashSet<string> open = new();
	private static string key;

	/// <summary>Where the chapter stands on the way. Slimes may rain and the moon may turn red on any day, so these two never count as far ahead.</summary>
	private static int Place(Chapter c) => c.ev != 1 ? c.Index : c.after == null ? 0 : RoadMap.Of(c.k)?.under is { } u ? GuideData.Chapters.FindIndex(q => q.k == u) : 0;

	private static (Chapter c, ulong at) asked;
	private static void Prepare(Chapter c)
	{
		// nothing changes while one page is being written
		if (asked == (c, Main.GameUpdateCount))
			return;
		asked = (c, Main.GameUpdateCount);
		var all = GuideData.Chapters;
		var done = all.Where(q => q.ev <= 1 && Progress.Done(q)).Select(q => q.k).ToHashSet();
		bool ahead = Place(c) > Progress.Next();
		string now = Main.worldID + "|" + Progress.Mode + "|" + Progress.Eternity + "|" + c.k + "|" + ahead + "|" + string.Join(",", done);
		if (key == now)
			return;
		key = now;
		memo.Clear();
		locked.Clear();
		open = done;
		// whoever looks ahead will have done by then all that the book asks for
		if (ahead)
			open.UnionWith(all.Where(q => q.ev <= 1 && q != c && Place(q) < Place(c) && RoadMap.Need(q.k) != "free").Select(q => q.k));
		// the event does not come before this boss, so he is beaten by then
		if (c.ev == 1 && c.after is { } a && Armory.Step(a == "mech" ? "twins" : a.Split(',')[0]) is var x)
			open.UnionWith(all.Where(q => q.ev == 0 && Armory.Step(q.k) <= x && RoadMap.Need(q.k) != "free").Select(q => q.k));
		if (open.Contains("eater") || open.Contains("brain"))
			open.UnionWith(new[] { "eater", "brain" });
		if (owner.Count > 0)
			return;
		foreach (var q in all)
			if (q.ev == 1 && q.k != "ev_slime" && q.npcs != null)
				foreach (int n in q.npcs)
					owner.TryAdd(n, q.k);
			else if (q.k == "champ")
				foreach (var b in q.b)
					owner.TryAdd(b.Type, q.k);
	}

	/// <summary>Chapters to be finished first, an empty list when nothing stands in the way.</summary>
	public static List<string> Of(Chapter c, int type)
	{
		Prepare(c);
		busy.Clear();
		return Find(type, out _, 0) ?? none;
	}

	private static string Key(int npc) => Progress.ChapterOf(npc) ?? owner.GetValueOrDefault(npc);
	/// <summary>The table knows ways that the game's lists do not: whatever can be had before the boss does not wait for him.</summary>
	private static bool Later(string k, int type) => k != null && !open.Contains(k) && Armory.Step(k) > Armory.Level(type);
	private static List<string> Way(string k) => k == null || open.Contains(k) ? none : new() { k };

	/// <param name="clean">False when the search ran in a circle: then the answer is only good for this one question.</param>
	private static List<string> Find(int type, out bool clean, int depth)
	{
		clean = true;
		if (memo.TryGetValue(type, out var known))
			return known;
		if (depth > 9 || !busy.Add(type))
		{
			clean = false;
			return null;
		}
		List<string> best = null;
		bool Better(List<string> l)
		{
			if (l != null && (best == null || l.Count < best.Count))
				best = l;
			return best is { Count: 0 };
		}
		// late: somebody drops it much later than it can be had, so there is another way
		bool natural = false, late = false, sealedOff = false;
		// fished, dug up or found in a chest
		if (Sources.Anyone(type) != null)
			Better(none);
		if (Origin.Found(type) is { } place)
		{
			natural = true;
			if (place.Length == 0)
				Better(none);
			foreach (string k in place)
				Better(Way(GuideData.Chapters.Any(q => q.k == k) && !Later(k, type) ? k : null));
		}
		foreach (var (npc, _, ev) in Sources.Drops(type))
		{
			natural = true;
			if (ev && !Progress.Eternity)
				sealedOff = true;
			else if (Later(Key(npc), type))
				late = true;
			else if (Better(Way(Key(npc))))
				break;
		}
		if (best is not { Count: 0 })
			foreach (var o in Sources.Sellers(type))
			{
				natural = true;
				// "once you have had this wood": such an offer is only for those who know the way already
				if (!trader.ContainsKey(o.Npc) && o.When.Length > 0 && Sources.Drops(type).Count > 0)
					continue;
				trader.TryGetValue(o.Npc, out var k);
				if (Later(k, type))
					late = true;
				else if (Better(Way(k)))
					break;
			}
		if (best is not { Count: 0 })
			foreach (var (box, _) in Sources.Boxes(type))
			{
				natural = true;
				var l = Find(box, out bool ok, depth + 1);
				clean &= ok || l is { Count: 0 };
				if (Better(l))
					break;
			}
		var recipes = GuideData.Recipes(type);
		// it lies in a chest, grows or is dug up
		if (!natural && recipes.Count == 0)
			Better(none);
		if (best is not { Count: 0 })
			foreach (var r in recipes)
			{
				var need = new HashSet<string>();
				bool can = true;
				foreach (var q in r.requiredItem)
				{
					// a banner is given for fifty of them: whoever has it knows the creature already
					if (q.createTile == TileID.Banners)
					{
						can = false;
						break;
					}
					var l = Least(GuideData.Variants(r, q.type), ref clean, depth);
					if (l == null)
					{
						can = false;
						break;
					}
					need.UnionWith(l);
				}
				if (can)
					foreach (int tile in r.requiredTile)
						if (Armory.Placers(tile) is { Count: > 0 } at)
							need.UnionWith(Least(at, ref clean, depth) ?? none);
				if (can && Better(need.ToList()))
					break;
			}
		if (best == null && late)
			best = none;
		// only Eternity Mode gives it, and this world knows no Eternity
		if (best == null && sealedOff)
			locked.Add(type);
		busy.Remove(type);
		if (clean || best is { Count: 0 })
			memo[type] = best;
		return best;
	}

	private static List<string> Least(IEnumerable<int> types, ref bool clean, int depth)
	{
		List<string> best = null;
		foreach (int t in types)
		{
			var l = Find(t, out bool ok, depth + 1);
			clean &= ok || l is { Count: 0 };
			if (l != null && (best == null || l.Count < best.Count))
				best = l;
			if (best is { Count: 0 })
				return best;
		}
		return best;
	}

	/// <summary>Does this very event give it: then it is no advice for the way there.</summary>
	public static bool Prize(Chapter c, int type) => c.ev == 1 && Of(c, type).Contains(c.k);

	/// <summary>Can all that stands in the way be done on this stage already.</summary>
	public static bool Possible(Chapter c, Chapter at, int type)
	{
		int x = Armory.Step(at.k);
		var need = Of(c, type);
		if (locked.Contains(type))
			return false;
		foreach (string k in need)
		{
			if (k == c.k || k == "ev_goblin")
				continue;
			var q = GuideData.Chapters.Find(z => z.k == k);
			if (q.ev == 0 ? Armory.Step(k) >= x && !at.k.Equals("hm") : q.after is { } a && a.Split(',').Min(z => Armory.Step(z == "mech" ? "twins" : z)) >= Math.Max(1, x))
				return false;
		}
		return true;
	}

	/// <summary>The chapter on the open page, null on the page of a thing.</summary>
	public static Chapter Page;
	public static string Word(int type) => Page == null ? null : Word(Page, type);

	/// <summary>"First: Goblin Army", or null. What the player has already needs no advice.</summary>
	public static string Word(Chapter c, IEnumerable<int> types, string say = "FirstDo")
	{
		var l = types.Where(t => Collected.State(t) is Got.No or Got.Before).SelectMany(t => Of(c, t)).Distinct().Select(k => GuideData.Chapters.Find(q => q.k == k)).OrderBy(Place).ToList();
		return l.Count == 0 ? null : FargoGuide.T(say, string.Join(", ", l.Select(q => q.Name)));
	}
	public static string Word(Chapter c, int type) => Word(c, new[] { type });

	/// <summary>What can be had right now stands before what needs something else first.</summary>
	public static List<int> Sort(Chapter c, IEnumerable<int> types) => types.OrderBy(t => Word(c, t) == null ? 0 : 1).ToList();
}
