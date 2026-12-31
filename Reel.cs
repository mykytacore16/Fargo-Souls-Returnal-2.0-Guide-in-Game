using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>
/// The very first opening of the book, once for every character in a world: pictures drawn dot by dot (tools/reel.py), in the same dots as the book itself.
/// The last picture is the open book with empty pages, there the ink of the real ones comes through.
/// </summary>
internal static partial class Book
{
	/// <summary>Pictures in a second, and how long the ink takes, in sixtieths of a second.</summary>
	private const float Speed = 24, Drying = 26;
	/// <summary>Where the book lies in a picture, in dots; one dot is two units of the book.</summary>
	private const int LeftOf = 30, TopOf = 118;
	private static bool staged;
	private static float reelAt, ink = 1;
	private static DeflateStream tape;
	private static Texture2D screen;
	private static Color[] colours, dots;
	private static byte[] now, step;
	private static int reached, length, rustle;

	/// <summary>Begins the reel if this character has never opened the book in this world.</summary>
	private static bool Curtain()
	{
		DropReel();
		(staged, ink) = (false, 1);
		if (GuidePlayer.Local.Seen("unfolded"))
			return false;
		GuidePlayer.Local.Mark("unfolded");
		return staged = Load();
	}

	/// <summary>Plays it once more for whoever asks.</summary>
	internal static void Encore()
	{
		GuidePlayer.Local.Unmark("unfolded");
		SetOpen(false, false);
		SetOpen(true);
	}

	private static bool Load()
	{
		var mod = ModContent.GetInstance<FargoGuide>();
		string file = $"Assets/reel_{(FargoGuide.Russian ? "ru" : "en")}.bin";
		if (!mod.FileExists(file))
			return false;
		var all = new MemoryStream(mod.GetFileBytes(file));
		using var r = new BinaryReader(all, Encoding.UTF8, true);
		int w = r.ReadInt32(), h = r.ReadInt32();
		(length, reached, reelAt, rustle) = (r.ReadInt32(), -1, 0, 0);
		colours = new Color[256];
		for (int i = 0; i < 256; i++)
			colours[i] = new Color(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
		(now, step, dots) = (new byte[w * h], new byte[w * h], new Color[w * h]);
		tape = new DeflateStream(all, CompressionMode.Decompress);
		screen = new Texture2D(Main.graphics.GraphicsDevice, w, h);
		return true;
	}

	/// <summary>Every picture holds only what is different from the one before.</summary>
	private static void Wind(int to)
	{
		if (reached >= to)
			return;
		for (; reached < to; reached++)
		{
			tape.ReadExactly(step);
			for (int i = 0; i < now.Length; i++)
				now[i] ^= step[i];
		}
		for (int i = 0; i < now.Length; i++)
			dots[i] = colours[now[i]];
		screen.SetData(dots);
	}

	private static void DropReel()
	{
		var t = screen;
		tape?.Dispose();
		(tape, screen, now, step, dots) = (null, null, null, null, null);
		if (t != null)
			Main.QueueMainThreadAction(t.Dispose);
	}

	/// <summary>One frame of it. False when it is over and the book has to be drawn.</summary>
	private static bool Play()
	{
		if (!staged)
		{
			ink = Math.Min(1, ink + beat / Drying);
			return false;
		}
		Main.LocalPlayer.mouseInterface = true;
		PlayerInput.LockVanillaMouseScroll("FargoGuide/Book");
		reelAt += beat / 60 * Speed;
		// nobody has to watch it: a click opens the book at once
		bool enough = reelAt > 4 && Main.mouseLeft && Main.mouseLeftRelease;
		if (enough)
			Main.mouseLeftRelease = false;
		if (enough || turn < 1 || reelAt >= length)
		{
			(staged, opening, ink) = (false, Covering, enough || turn < 1 ? 1 : 0);
			DropReel();
			return false;
		}
		try
		{
			Wind((int)reelAt);
		}
		catch (Exception e)
		{
			ModContent.GetInstance<FargoGuide>().Logger.Warn("The opening of the book cannot be reached", e);
			(staged, opening) = (false, Covering);
			DropReel();
			return false;
		}
		for (; rustle < 7 && reelAt >= 18 + rustle * 3.9f; rustle++)
			SoundEngine.PlaySound(SoundID.Grass with { Volume = .20f, Pitch = .25f + rustle * .06f, PitchVariance = .2f, MaxInstances = 8 });
		Crisp(() => Img(screen, -2 * LeftOf, -2 * TopOf, 2 * screen.Width, 2 * screen.Height, Color.White));
		return true;
	}
}
