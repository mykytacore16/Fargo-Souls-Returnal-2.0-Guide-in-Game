using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Terraria;
using Terraria.ID;

namespace FargoGuide;

internal static partial class Pages
{
	/// <summary>
	/// The words of the game about a thing. Jokes in quotes explain nothing.
	/// Beside a text written by hand only two kinds of lines are worth reading: a number that is not told there yet, and what a thing of a mod protects from.
	/// </summary>
	private static string Telling(int type, About told)
	{
		int lang = FargoGuide.Russian ? 0 : 1;
		string known = told?.a == null ? null : string.Join(" ", (told.n ?? Array.Empty<string[]>()).Prepend(told.a).Select(q => q[lang]));
		var had = known == null ? null : Numbers(known).ToHashSet();
		// a sentence may take several lines, it is judged as a whole
		var all = new List<string>();
		foreach (string q in Serious(Info.Tooltip(type)))
			if (all.Count > 0 && (char.IsLower(q[0]) || all[^1][^1] is ',' or ':'))
				all[^1] += " " + q;
			else
				all.Add(q);
		return Told.Sentences(all.Where(q => had == null || Numbers(q).Any(n => !had.Contains(n)) || type >= ItemID.Count && Immune(q) && !Immune(known)).Select(q => q[^1] == '»' ? q + "." : q));
	}

	private static bool Immune(string s) => Regex.IsMatch(s, "immun|иммунитет|невосприимчив", RegexOptions.IgnoreCase);

	/// <summary>The game says about a painting only who made it, in quotes.</summary>
	private static string Painter(int type) => ContentSamples.ItemsByType[type].createTile is >= 0 and var tile && TileID.Sets.FramesOnKillWall[tile]
		&& Info.Tooltip(type).Select(q => Regex.Match(q, @"^['«""](\p{Lu}[\p{L} ]*\.[\p{L} .]*)['»""]\.?$")).FirstOrDefault(m => m.Success) is { } m ? FargoGuide.T("Painter", m.Groups[1].Value.TrimEnd('.')) : null;

	private static IEnumerable<string> Numbers(string s) => Regex.Matches(s, @"\d+(?:[.,]\d+)?").Select(m => m.Value.Replace(',', '.'));

	private const string OpenMarks = "«\"“'‘„", CloseMarks = "»\"”'’“";
	/// <summary>Lines without the jokes in quotes, which may go on over several lines.</summary>
	private static IEnumerable<string> Serious(List<string> l)
	{
		static bool Ends(string s) => s.TrimEnd('.', '!', '?') is { Length: > 0 } t && CloseMarks.Contains(t[^1]);
		for (int i = 0; i < l.Count; i++)
		{
			if (!OpenMarks.Contains(l[i][0]))
			{
				yield return l[i];
				continue;
			}
			// a name in quotes at the beginning of a line is not a joke
			int end = l.FindIndex(i, Ends);
			if (end < 0 && l[i].IndexOfAny(CloseMarks.ToCharArray(), 1) > 0)
				yield return l[i];
			else
				i = Math.Max(i, end);
		}
	}

	/// <summary>A part that only the other evil of the world gives.</summary>
	private static bool Foreign(Recipe r, int type) => GuideData.Variants(r, type).All(v =>
	{
		if (v is ItemID.RottenChunk or ItemID.Vertebrae)
			return v == ItemID.RottenChunk == WorldGen.crimson;
		var o = Origin.Of(v);
		bool From(string boss, string place) => o?.b?.Contains(boss) == true || o?.p is { } p && p.EndsWith(place);
		bool dark = From("eater", "Corruption"), red = From("brain", "Crimson");
		return dark != red && dark == WorldGen.crimson;
	});

	/// <summary>The recipe that can be made in this world, or the first one if none can.</summary>
	internal static Recipe Here(int type) => GuideData.Recipes(type).OrderBy(r => r.requiredItem.Any(q => Foreign(r, q.type)) ? 1 : 0).FirstOrDefault();

	/// <summary>Does a fact name the thing it is about: "he is not afraid of frost" means nothing on another page. The end of a Russian word changes, its beginning stays.</summary>
	private static bool Named(Bit q) => (q.Item > 0 ? Lang.GetItemNameValue(q.Item) : Lang.GetNPCNameValue(q.Npc)) is { Length: > 3 } n && q.Text.Contains(n[..Math.Min(5, n.Length)], StringComparison.OrdinalIgnoreCase);
}

internal static partial class Book
{
	/// <summary>Words of a line. A number stays with the word before it, if there is place for both.</summary>
	private static IEnumerable<string> Words(string par, float width, float scale, bool big)
	{
		var l = par.Split(' ');
		for (int i = 0; i < l.Length; i++)
		{
			string w = l[i];
			while (i + 1 < l.Length && w.Length > 0 && (char.IsLetter(w[^1]) || w[^1] is '.' or ':') && Counts(l[i + 1]) && Width(w + " " + l[i + 1], scale, big) <= width)
				w += " " + l[++i];
			yield return w;
		}
	}
	/// <summary>Is the word only a number: 21, ×12, 45%.</summary>
	private static bool Counts(string w)
	{
		int from = w.Length > 0 && w[0] is '×' or '+' or '-' ? 1 : 0, to = w.Length;
		while (to > from && w[to - 1] is '.' or ',' or '%' or ')' or ';' or ':')
			to--;
		for (int i = from; i < to; i++)
			if (!char.IsDigit(w[i]))
				return false;
		return to > from;
	}
}
