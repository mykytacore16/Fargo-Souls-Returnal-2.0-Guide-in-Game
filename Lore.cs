using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>
/// Pages of the encyclopedia that are neither an item nor a creature nor a place: effects, and how the world works.
/// </summary>
internal static partial class Lore
{
	/// <summary>The list of all these pages; its articles follow it. An effect has the number of the buff added to Buffs.</summary>
	public const int Index = 30_000_000, Buffs = 40_000_000;
	public static bool Is(int page) => page >= Index;
	public static bool IsBuff(int page) => page > Buffs;
	public static int Buff(int id) => Buffs + id;
}

/// <summary>An effect with its icon and a word about it. A click opens its page.</summary>
internal class BuffWay : Block
{
	private readonly int buff, seed;
	private readonly List<string> name, note;
	private const float S = .92f, NS = .82f, L = 21.6f, NL = 18.8f, Box = 34;
	public BuffWay(int buff, string note, int seed, float w)
	{
		this.buff = buff;
		this.seed = seed;
		name = Fit(Effects.Name(buff), w - Box - 9, S);
		this.note = Fit(note, w - Box - 9, NS);
		W = Math.Min(w, Box + 9 + Math.Max(name.Max(q => Book.Width(q, S)), this.note.Count == 0 ? 0 : this.note.Max(q => Book.Width(q, NS))) + 3);
		H = Math.Max(Box, name.Count * L + this.note.Count * NL) + 5;
		Tilt = Lean(seed, .014f);
	}
	public override void Draw(float x, float y)
	{
		bool on = Book.In(x - 2, y - 2, W + 4, H + 2), debuff = Effects.Bad(buff);
		if (TextureAssets.Buff[buff] is { } t)
			Book.Pixels(Measure.Ready(t), null, x + Box / 2, y + Box / 2, Box, Box, 99, null, true);
		var c = on ? Book.Red : debuff ? Book.Red * .9f : Book.Accent;
		for (int i = 0; i < name.Count; i++)
			Book.Text(name[i], x + Box + 9, y + i * L, S, c);
		Book.Under(x + Box + 9, y + name.Count * L - 3, Book.Width(name[^1], S), c * (on ? 1 : .6f), on ? 1.9f : 1.1f, seed);
		Text(note, x + Box + 9, y + name.Count * L + 1, NS, NL, Book.Ink);
		if (on)
			Book.Lead(Lore.Buff(buff), Effects.Name(buff));
	}
}

// Every part of an article that is counted from the game itself lives in a file of its own. A part that has nothing to say puts nothing on the page.
internal static partial class Pages
{
	/// <summary>After the words about an item: set of armor, tool, wings, hook, mount, projectile, modifiers.</summary>
	static partial void ItemGear(int type);
	/// <summary>The effect it gives, what is made at this station, whose banner it is, bait, critter, furniture.</summary>
	static partial void ItemUse(int type);
	/// <summary>Before the recipes: what Shimmer makes of it and from what.</summary>
	static partial void ItemShimmer(int type);
	/// <summary>Fargo: wizard and force upgrades, what Mutant's Mod adds, what Eternity changes.</summary>
	static partial void ItemFargo(int type);
	/// <summary>Numbers of a creature in every difficulty, when and where it appears, immunities, coins, variants.</summary>
	static partial void BeastFacts(int npc);
	/// <summary>How it moves in, whom it likes, what it sells and when.</summary>
	static partial void BeastTown(int npc);
	/// <summary>What Eternity changes in it and which effects it puts on you.</summary>
	static partial void BeastFargo(int npc);
	/// <summary>What the place is, its dangers, what any creature there may drop, who likes to live there.</summary>
	static partial void LandFacts(string place);
}
