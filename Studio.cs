using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>
/// Everything slow happens here, on other threads: drawings are drawn, pale views and bosses are unpacked while the reader still looks at the page before.
/// The game itself only hands finished pictures to the video card, a few at a time, so turning a page never makes it stumble.
/// </summary>
internal static class Studio
{
	private class Job
	{
		public string Key;
		public Func<(byte[] px, int w, int h)> Work;
		public byte[] Px;
		public int W, H, Age;
		public Texture2D T;
		public bool Taken;
		public ulong Used;
		/// <summary>Moment when it was first seen, in seconds. A picture that comes late appears softly.</summary>
		public double Seen = -1;
		public bool Late;
	}

	private static readonly Dictionary<string, Job> all = new();
	private static readonly ConcurrentQueue<Job> first = new(), later = new(), done = new();
	private static int workers, age;
	private static long bytes;
	private static ulong frame;
	private static readonly int hands = Math.Clamp(Environment.ProcessorCount / 4, 1, 3);

	/// <summary>Everything is done at once, on this very thread: for taking pictures of pages.</summary>
	internal static bool Now;
	/// <summary>How many pictures are still in work.</summary>
	internal static int Waiting => first.Count + later.Count + done.Count + workers;

	/// <summary>The picture, or null while it is not ready.</summary>
	/// <param name="fade">How far it has already appeared.</param>
	public static Texture2D Get(string key, Func<(byte[], int, int)> work, out float fade)
	{
		var j = Order(key, work, false);
		j.Used = frame;
		fade = 0;
		if (j.T == null)
		{
			j.Late = true;
			return null;
		}
		if (j.Seen < 0)
			j.Seen = Book.Clock;
		fade = j.Late ? MathHelper.Clamp((float)(Book.Clock - j.Seen) * 6, 0, 1) : 1;
		return j.T;
	}

	/// <summary>Asks for a picture that will be needed soon.</summary>
	public static void Soon(string key, Func<(byte[], int, int)> work) => Order(key, work, true).Used = frame;

	private static Job Order(string key, Func<(byte[], int, int)> work, bool soon)
	{
		if (all.TryGetValue(key, out var j))
		{
			// it was ordered in advance and is needed right now
			if (!soon && !j.Taken && j.T == null && !Now && !j.Late)
				first.Enqueue(j);
			if (Now && j.T == null)
				Finish(j);
			return j;
		}
		all[key] = j = new Job { Key = key, Work = work, Age = age, Used = frame };
		if (Now)
		{
			Finish(j);
			return j;
		}
		(soon ? later : first).Enqueue(j);
		Hire();
		return j;
	}

	private static void Finish(Job j)
	{
		j.Taken = true;
		Do(j);
		Hand(j);
		j.Late = false;
	}

	/// <summary>A file of the mod through its own door. The usual way is for one reader at a time: another thread that comes in between gets an error, and a portrait would be missing.</summary>
	internal static byte[] Read(Mod mod, string name)
	{
		using var s = mod.GetFileStream(name, true);
		using var m = new System.IO.MemoryStream();
		s.CopyTo(m);
		return m.ToArray();
	}

	private static void Do(Job j)
	{
		// one failure is no reason to leave a hole in the page
		for (int turn = 0; turn < 4; turn++)
			try
			{
				(j.Px, j.W, j.H) = j.Work();
				break;
			}
			catch (Exception e)
			{
				ModContent.GetInstance<FargoGuide>()?.Logger.Warn("Drawing " + j.Key + ", attempt " + (turn + 1) + ": " + e.Message);
				if (!Now)
					System.Threading.Thread.Sleep(15 * (turn + 1));
			}
		j.Work = null;
	}

	private static void Hire()
	{
		while (workers < hands && workers < first.Count + later.Count)
		{
			System.Threading.Interlocked.Increment(ref workers);
			Task.Run(() =>
			{
				try
				{
					while (first.TryDequeue(out var j) || later.TryDequeue(out j))
					{
						lock (j)
						{
							if (j.Taken)
								continue;
							j.Taken = true;
						}
						if (j.Age != age)
							continue;
						Do(j);
						done.Enqueue(j);
					}
				}
				finally
				{
					System.Threading.Interlocked.Decrement(ref workers);
				}
			});
		}
	}

	private static readonly Dictionary<string, int> missed = new();
	private static void Hand(Job j)
	{
		if (j.Px == null && j.T == null && missed.TryGetValue(j.Key, out int n) is var known && (known ? n : 0) < 6)
		{
			// it may be ordered once more the next time the page needs it
			missed[j.Key] = (known ? n : 0) + 1;
			all.Remove(j.Key);
			return;
		}
		if (j.Px == null || j.T != null)
			return;
		j.T = new Texture2D(Main.graphics.GraphicsDevice, j.W, j.H, false, SurfaceFormat.Color);
		j.T.SetData(j.Px);
		bytes += j.Px.Length;
		j.Px = null;
	}

	/// <summary>Once a frame: finished pictures go to the video card, but never so many that a frame gets longer.</summary>
	public static void Pump()
	{
		frame++;
		long left = 3_000_000;
		while (left > 0 && done.TryDequeue(out var j))
		{
			if (j.Age != age)
				continue;
			left -= j.Px?.Length ?? 0;
			Hand(j);
		}
		if (first.Count + later.Count > 0)
			Hire();
		// pictures of pages that were read long ago make room for new ones
		if (bytes > 160_000_000 && frame % 30 == 0)
			foreach (var j in all.Values.Where(q => q.T != null && frame - q.Used > 240).OrderBy(q => q.Used).Take(24).ToList())
				Drop(j);
	}

	private static void Drop(Job j)
	{
		bytes -= j.W * (long)j.H * 4;
		j.T.Dispose();
		all.Remove(j.Key);
	}

	/// <summary>Frees everything, for example when the size of the book changes.</summary>
	public static void Clear()
	{
		age++;
		var old = all.Values.Select(q => q.T).Where(q => q != null).ToList();
		all.Clear();
		first.Clear();
		later.Clear();
		done.Clear();
		bytes = 0;
		if (old.Count > 0)
			Main.QueueMainThreadAction(() => old.ForEach(t => t.Dispose()));
	}

	/// <summary>Reads a small packed picture.</summary>
	public static (byte[], int, int) Unpack(byte[] file)
	{
		using var s = new MemoryStream(file);
		Texture2D.TextureDataFromStreamEXT(s, out int w, out int h, out byte[] px);
		return (px, w, h);
	}

	/// <summary>The computer translates a method when it is used for the first time. That is done in advance, or the first opening of the book would take a moment.</summary>
	public static void Warm(Assembly code) => Task.Run(() =>
	{
		foreach (var t in code.GetTypes().Where(t => t.Namespace == nameof(FargoGuide) && !t.ContainsGenericParameters))
			foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
				try
				{
					if (!m.IsAbstract && !m.ContainsGenericParameters)
						System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle);
				}
				catch { }
	});
}

internal static partial class Book
{
	private static readonly System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
	/// <summary>Seconds, and how much of a usual frame (a sixtieth of a second) has passed since the last one: everything moves equally fast on every screen.</summary>
	internal static double Clock { get; private set; }
	private static float beat = 1;
	/// <summary>Scale of the open book at rest: drawings are made for it.</summary>
	internal static float Rest = 1;

	private static void Tick()
	{
		double now = watch.Elapsed.TotalSeconds;
		beat = MathHelper.Clamp((float)(now - Clock) * 60, .05f, 3);
		Clock = now;
	}

	/// <summary>Moves a value towards its goal, by this part of the way in a sixtieth of a second.</summary>
	private static void Glide(ref float v, float to, float part) => v += (to - v) * (1 - MathF.Pow(1 - part, beat));
	internal static float Glided(float v, float to, float part) => v + (to - v) * (1 - MathF.Pow(1 - part, beat));

	// ---------- pictures that are made in the background ----------
	private static Dictionary<string, Quill.Drawn> inks = new();
	public static void LoadInks(Mod mod) => inks = Quill.Read(mod.GetFileBytes("Assets/ink.bin"));
	public static Quill.Drawn Inked(string name) => inks.GetValueOrDefault(name);
	public static IEnumerable<string> InkNames => inks.Keys;

	private static readonly Dictionary<string, Func<(byte[], int, int)>> readers = new();
	/// <summary>Packed picture from the mod: a pale view, a boss, a study.</summary>
	private static Func<(byte[], int, int)> Reader(string name)
	{
		if (readers.TryGetValue(name, out var f))
			return f;
		var mod = ModContent.GetInstance<FargoGuide>();
		if (!name.StartsWith("Back/"))
			return readers[name] = () => Studio.Unpack(Studio.Read(mod, "Assets/" + name + ".img"));
		// a pale view is only light and dark, its colour comes from the chapter
		return readers[name] = () =>
		{
			var (px, w, h) = Studio.Unpack(Studio.Read(mod, "Assets/" + name + ".img"));
			for (int i = 0; i < px.Length; i += 4)
				px[i + 3] = px[i];
			return (px, w, h);
		};
	}

	public static void Soft(string name, float x, float y, float w, float h, Color c, SpriteEffects fx = SpriteEffects.None)
	{
		if (Studio.Get(name, Reader(name), out float a) is { } t)
			Img(t, x, y, w, h, c * a, null, fx);
	}
	/// <summary>A photograph made to the size it has on the screen: every pixel is the mean of those it covers, so small things stay clear.</summary>
	public static void Snapshot(string name, float x, float y, float w, float h, bool flip)
	{
		int pw = (int)MathF.Round(w * Dots), ph = (int)MathF.Round(h * Dots);
		if (pw < 2 || ph < 2)
			return;
		var read = Reader("Plan/" + name);
		if (Studio.Get($"plan|{name}|{pw}|{ph}", () => Fitted(read(), pw, ph), out float a) is not { } t)
			return;
		var at = P(x, y);
		if (Math.Abs(K - Rest) < .001f)
			at = new Vector2(MathF.Round(at.X * Main.UIScale), MathF.Round(at.Y * Main.UIScale)) / Main.UIScale;
		Sb.Draw(t, at, null, Color.White * (Alpha * a), 0, Vector2.Zero, K / Dots, flip ? SpriteEffects.FlipHorizontally : 0, 0);
	}

	private static (byte[], int, int) Fitted((byte[] px, int w, int h) q, int w, int h)
	{
		if (q.w == w && q.h == h)
			return q;
		var res = new byte[w * h * 4];
		float kx = q.w / (float)w, ky = q.h / (float)h;
		for (int y = 0; y < h; y++)
		{
			float y0 = y * ky, y1 = Math.Min(q.h, y0 + Math.Max(1, ky));
			for (int x = 0; x < w; x++)
			{
				float x0 = x * kx, x1 = Math.Min(q.w, x0 + Math.Max(1, kx)), r = 0, g = 0, b = 0, all = 0;
				for (int j = (int)y0; j < y1; j++)
				{
					float wy = Math.Min(j + 1, y1) - Math.Max(j, y0);
					for (int i = (int)x0; i < x1; i++)
					{
						float k = wy * (Math.Min(i + 1, x1) - Math.Max(i, x0));
						int o = (j * q.w + i) * 4;
						(r, g, b, all) = (r + q.px[o] * k, g + q.px[o + 1] * k, b + q.px[o + 2] * k, all + k);
					}
				}
				int d = (y * w + x) * 4;
				(res[d], res[d + 1], res[d + 2], res[d + 3]) = ((byte)(r / all + .5f), (byte)(g / all + .5f), (byte)(b / all + .5f), 255);
			}
		}
		return (res, w, h);
	}
	public static void SoftSoon(string name) => Studio.Soon(name, Reader(name));

	/// <summary>One drawing of one place in the book: which one, how large and by which movement of the hand.</summary>
	internal readonly record struct Pose(string Name, float W, float H, bool Flip, int Seed, float Rough, float Pen = 1.25f, float Turn = 0)
	{
		public string Key(float k) => $"{Name}|{(int)(W * k)}|{(int)(H * k)}|{(Flip ? 1 : 0)}{Seed}|{(int)(Rough * 10)}|{(int)(Pen * 100)}|{(int)(Turn * 500)}";
	}

	private static Func<(byte[], int, int)> Hand(Pose p, Quill.Drawn d, float k) => () =>
	{
		var (a, w, h) = Quill.Draw(d, p.W, p.H, k, p.Flip, p.Seed, p.Rough, p.Pen, p.Turn);
		var px = new byte[a.Length * 4];
		for (int i = 0, o = 0; i < a.Length; i++, o += 4)
			px[o] = px[o + 1] = px[o + 2] = px[o + 3] = a[i];
		return (px, w, h);
	};

	private static float Dots => Rest * Main.UIScale;

	public static void Sketched(Pose p, float x, float y, Color c, Quill.Drawn d = null)
	{
		d ??= Inked(p.Name);
		if (d == null || p.W < 2 || p.H < 2)
			return;
		float k = Dots;
		if (Studio.Get(p.Key(k), Hand(p, d, k), out float a) is not { } t)
			return;
		var at = P(x - Quill.Pad, y - Quill.Pad);
		// at rest every dot of the drawing is a dot of the screen
		if (Th == 0 && Math.Abs(K - Rest) < .001f)
			at = new Vector2(MathF.Round(at.X * Main.UIScale), MathF.Round(at.Y * Main.UIScale)) / Main.UIScale;
		Sb.Draw(t, at, null, c * (Alpha * a), Th, Vector2.Zero, K / k, SpriteEffects.None, 0);
	}
	public static void SketchedSoon(Pose p, Quill.Drawn d = null)
	{
		d ??= Inked(p.Name);
		if (d != null && p.W >= 2 && p.H >= 2)
			Studio.Soon(p.Key(Dots), Hand(p, d, Dots));
	}

	/// <summary>Colour of the pale views behind the writing.</summary>
	internal static Color Haze => Color.Lerp(new Color(74, 60, 48), Accent, .42f);

	/// <summary>Colour of the pen: almost black, with a breath of the colour of the chapter.</summary>
	internal static Color Nib => Color.Lerp(new Color(56, 38, 38), Accent, .16f);
}
