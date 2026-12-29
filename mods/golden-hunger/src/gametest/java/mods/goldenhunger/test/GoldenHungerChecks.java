package mods.goldenhunger.test;

import mods.goldenhunger.GoldenHunger;
import net.fabricmc.fabric.api.client.gametest.v1.context.ClientGameTestContext;
import net.fabricmc.fabric.api.client.gametest.v1.context.TestServerContext;
import net.minecraft.client.Minecraft;
import net.minecraft.server.MinecraftServer;
import net.minecraft.server.level.ServerPlayer;

import java.util.function.Consumer;

/** In-game checks: really eats food, then compares the golden outline with the saturation the server has. */
@SuppressWarnings("UnstableApiUsage")
final class GoldenHungerChecks {
	private GoldenHungerChecks() {}

	/** `toggleHud`: what F1 does (hide or show the HUD); it changed between game versions. */
	static void run(ClientGameTestContext context, TestServerContext server, String where, boolean own, Consumer<Minecraft> toggleHud) {
		check(GoldenHunger.quarters(0) == 0 && GoldenHunger.quarters(0.1F) == 1 && GoldenHunger.quarters(2) == 4 && GoldenHunger.quarters(9.6F) == 20
				&& GoldenHunger.quarters(20) == 40, "saturation is turned into the right number of pieces");
		server.runCommand("difficulty normal");
		server.runCommand("gamerule spawn_monsters false");
		server.runCommand("gamerule natural_health_regeneration false"); // healing uses up saturation
		server.runCommand("time set day");
		server.runCommand("gamemode survival @a");

		food(server, 10, 0);
		context.waitTicks(10);
		check(shown(context) == 0, where + ": nothing without saturation");
		context.takeScreenshot(where + "-0-none");

		eat(context, server, "golden_apple");
		check(saturation(server) > 9.5F && shown(context) == GoldenHunger.quarters(saturation(server)), where + ": golden apple: " + shown(context) + " quarters for " + saturation(server));
		context.takeScreenshot(where + "-1-golden-apple");

		// With a full hunger bar, a golden apple can still be eaten: the server doesn't report the new saturation then.
		food(server, 20, 1);
		context.waitTicks(10);
		eat(context, server, "golden_apple");
		check(saturation(server) > 10 && shown(context) == GoldenHunger.quarters(saturation(server)), where + ": golden apple when full: " + shown(context) + " quarters for " + saturation(server));

		food(server, 14, 0);
		context.waitTicks(10);
		eat(context, server, "cooked_beef");
		check(saturation(server) > 12 && shown(context) == GoldenHunger.quarters(saturation(server)), where + ": steak: " + shown(context) + " quarters for " + saturation(server));
		context.takeScreenshot(where + "-2-steak");

		if (own) {
			float before = saturation(server);
			server.runOnServer(s -> player(s).getFoodData().addExhaustion(20)); // like a lot of sprinting and jumping
			context.waitTicks(20);
			check(saturation(server) < before - 3 && shown(context) == GoldenHunger.quarters(saturation(server)), where + ": goes down as it's used: " + shown(context) + " quarters for " + saturation(server));
			context.takeScreenshot(where + "-3-used");
		}
		server.runOnServer(s -> player(s).getFoodData().setSaturation(0));
		context.waitTicks(10);
		check(shown(context) == 0, where + ": gone when it's used up");

		food(server, 20, 20);
		context.waitTicks(10);
		check(shown(context) == 40, where + ": all ten pieces");
		context.takeScreenshot(where + "-4-full");

		hiddenWhile(context, where + ": hidden by F1", () -> context.runOnClient(toggleHud::accept));
		context.runOnClient(toggleHud::accept);
		hiddenWhile(context, where + ": hidden in creative mode", () -> server.runCommand("gamemode creative @a"));
		server.runCommand("gamemode survival @a");
		server.runCommand("execute at @p run summon horse ~ ~ ~ {Tame:1b,NoAI:1b,Tags:[\"ride\"]}");
		context.waitTicks(10);
		hiddenWhile(context, where + ": hidden on a horse, where its hearts take the place of the hunger bar", () -> server.runCommand("ride @p mount @e[tag=ride,limit=1]"));
		context.takeScreenshot(where + "-5-horse");
		server.runCommand("ride @p dismount");
		context.waitTicks(10);
		int frames = frames(context);
		context.waitTicks(10);
		check(frames(context) > frames, where + ": back after getting off");
	}

	private static void hiddenWhile(ClientGameTestContext context, String what, Runnable change) {
		change.run();
		context.waitTicks(10);
		int frames = frames(context);
		context.waitTicks(10);
		check(frames(context) == frames, what);
	}

	private static void eat(ClientGameTestContext context, TestServerContext server, String item) {
		server.runCommand("item replace entity @p weapon.mainhand with minecraft:" + item);
		context.waitTicks(10);
		context.getInput().holdKeyFor(o -> o.keyUse, 45);
		context.waitTicks(10);
		check(server.computeOnServer(s -> player(s).getMainHandItem().isEmpty()), item + " was eaten");
	}

	private static void food(TestServerContext server, int food, float saturation) {
		server.runOnServer(s -> {
			player(s).getFoodData().setFoodLevel(food);
			player(s).getFoodData().setSaturation(saturation);
			player(s).resetSentInfo(); // tell the player's game
		});
	}

	private static ServerPlayer player(MinecraftServer server) {
		return server.getPlayerList().getPlayers().getFirst();
	}

	private static float saturation(TestServerContext server) {
		return server.computeOnServer(s -> player(s).getFoodData().getSaturationLevel());
	}

	private static int shown(ClientGameTestContext context) {
		return context.computeOnClient(mc -> GoldenHunger.shown);
	}

	private static int frames(ClientGameTestContext context) {
		return context.computeOnClient(mc -> GoldenHunger.frames);
	}

	private static void check(boolean ok, String what) {
		if (!ok) throw new AssertionError("FAILED: " + what);
		System.out.println("[goldenhunger-test] PASS: " + what);
	}
}
