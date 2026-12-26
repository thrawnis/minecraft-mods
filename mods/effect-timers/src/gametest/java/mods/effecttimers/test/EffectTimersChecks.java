package mods.effecttimers.test;

import java.util.List;
import java.util.function.Consumer;

import mods.effecttimers.EffectTimers;
import net.fabricmc.fabric.api.client.gametest.v1.context.ClientGameTestContext;
import net.fabricmc.fabric.api.client.gametest.v1.context.TestServerContext;
import net.minecraft.client.Minecraft;

/** In-game checks: real effects given by the server, compared with the lines drawn on the screen. */
@SuppressWarnings("UnstableApiUsage")
final class EffectTimersChecks {
	private EffectTimersChecks() {}

	/** `toggleHud`: what F1 does (hide or show the HUD); it changed between game versions. */
	static void run(ClientGameTestContext context, TestServerContext server, Consumer<Minecraft> toggleHud) {
		check(EffectTimers.time(8).equals("0:08") && EffectTimers.time(90).equals("1:30") && EffectTimers.time(3725).equals("1:02:05")
				&& EffectTimers.time(-1).equals("∞"), "times are written right");

		server.runCommand("gamerule spawn_monsters false");
		server.runCommand("time set day");
		server.runCommand("gamemode survival @a");
		server.runCommand("effect clear @a");
		context.waitTicks(20);
		check(shown(context).isEmpty(), "no effects: nothing shown");

		server.runCommand("effect give @a speed 90 1");
		server.runCommand("effect give @a strength 480");
		server.runCommand("effect give @a fire_resistance infinite");
		server.runCommand("effect give @a jump_boost 12 3");
		server.runCommand("effect give @a luck 60 0 true"); // hidden: has no icon in the normal game either
		context.waitTicks(10);
		List<String> lines = shown(context);
		check(lines.equals(List.of("Jump Boost IV 0:12", "Speed II 1:30", "Strength 8:00", "Fire Resistance ∞")), "names, levels and times, soonest first " + lines);
		context.takeScreenshot("1-effects");

		context.waitTicks(60); // 3 seconds
		lines = shown(context);
		check(lines.equals(List.of("Jump Boost IV 0:09", "Speed II 1:27", "Strength 7:57", "Fire Resistance ∞")), "counts down " + lines);
		context.takeScreenshot("2-ending-soon");
		context.waitTicks(200);
		lines = shown(context);
		check(lines.size() == 3 && lines.getFirst().startsWith("Speed II"), "gone when it runs out " + lines);

		for (int i = 0; i < 6; i++) server.runCommand("say chat message " + i);
		context.waitTicks(10);
		context.takeScreenshot("3-with-chat");
		context.getInput().resizeWindow(1280, 720); // a larger GUI scale
		context.waitTicks(10);
		context.takeScreenshot("3-larger-window");

		context.runOnClient(toggleHud::accept);
		context.waitTicks(5);
		int frames = context.computeOnClient(mc -> EffectTimers.frames);
		context.waitTicks(10);
		check(context.computeOnClient(mc -> EffectTimers.frames) == frames, "F1 hides it");
		context.runOnClient(toggleHud::accept);
		context.waitTicks(10);
		check(shown(context).size() == 3, "F1 again shows it again");

		for (String effect : List.of("haste", "slowness", "mining_fatigue", "regeneration", "resistance", "water_breathing", "night_vision",
				"hunger", "health_boost", "absorption", "saturation", "slow_falling", "conduit_power")) {
			server.runCommand("effect give @a " + effect + " 3700");
		}
		context.waitTicks(10);
		check(shown(context).size() == 16, "all of many effects shown " + shown(context));
		context.takeScreenshot("4-many");

		server.runCommand("effect clear @a");
		context.waitTicks(10);
		check(shown(context).isEmpty(), "cleared (like drinking milk): nothing shown");
	}

	private static List<String> shown(ClientGameTestContext context) {
		return context.computeOnClient(mc -> EffectTimers.shown);
	}

	private static void check(boolean ok, String what) {
		if (!ok) throw new AssertionError("FAILED: " + what);
		System.out.println("[effecttimers-test] PASS: " + what);
	}
}
