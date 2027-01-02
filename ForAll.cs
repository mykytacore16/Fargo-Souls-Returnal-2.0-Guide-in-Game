using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;

namespace FargoGuide;

internal static partial class Pages
{
	/// <summary>A page for everybody: what keeps alive and what moves, whatever one fights with.</summary>
	private static void ForAll(Chapter c)
	{
		if (c.acc == null || !c.acc.TryGetValue("all", out var own))
			return;
		var rows = new List<(int main, List<int> other, string k)>();
		foreach (var (k, n) in new[] { ("S", 2), ("M", 2), ("D", 1) })
			rows.AddRange(own[k].Select(g => Gate.Sort(Gate.Page, Types(g).Where(t => Armory.Open(c, t) && Gate.Possible(Gate.Page, c, t)))).Where(g => g.Count > 0).Take(n).Select(g => (g[0], g.Skip(1).Where(t => Like(t, g[0])).Take(4).ToList(), k)));
		if (rows.Count == 0)
			return;
		// beside every thing stand others of its kind that may take its place
		var taken = rows.SelectMany(r => r.other.Prepend(r.main)).ToHashSet();
		var spare = styles.SelectMany(s => Known("all", s.k)).Distinct().Where(t => !taken.Contains(t) && Ready(c, t) && Gate.Possible(Gate.Page, c, t)).ToList();
		var old = spare.Concat(taken).SelectMany(t => Inside(t)).ToHashSet();
		spare = spare.Where(t => !old.Contains(t)).OrderBy(t => Gate.Word(t) == null ? 0 : 1).ThenByDescending(Armory.Level).ToList();
		foreach (var (main, other, k) in rows)
			foreach (int t in spare.Where(t => Kinds.Of(t) == Kinds.Of(main) && Known("all", k).Contains(t)).Take(4 - other.Count).ToList())
			{
				other.Add(t);
				spare.Remove(t);
			}
		// the second choices are the first to go when there is no room
		rows = rows.GroupBy(r => r.k).SelectMany(g => g.Select((r, i) => (r, i))).OrderBy(q => q.i).Select(q => q.r).ToList();
		int seed = note, m = rows.Count;
		note += rows.Count;
		Block All(float w) => new Pile(new Block[] { new TextBlock(FargoGuide.T("ForAllText"), .88f, Book.Faded, w) }.Concat(rows.Take(m).Select((r, i) => (Block)new Swap(r.main, r.other, seed + i, w))).ToArray(), 5);
		while (m > 1 && All(424).H > 405)
			m--;
		Head("ForAll", All, 424);
	}
}
