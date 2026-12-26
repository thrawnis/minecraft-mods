package mods.hitflash.test;

import java.util.ArrayList;
import java.util.List;

import mods.hitflash.FlashingEntity;
import mods.hitflash.FlashingState;
import mods.hitflash.HitFlash;
import net.fabricmc.fabric.api.client.gametest.v1.context.ClientGameTestContext;
import net.fabricmc.fabric.api.client.gametest.v1.context.TestServerContext;
import net.minecraft.client.Minecraft;
import net.minecraft.client.renderer.entity.LivingEntityRenderer;
import net.minecraft.client.renderer.entity.state.LivingEntityRenderState;
import net.minecraft.client.renderer.texture.OverlayTexture;
import net.minecraft.world.entity.LivingEntity;

/** In-game checks: real hits on real mobs, looking at what the game is about to draw every tick. */
@SuppressWarnings("UnstableApiUsage")
final class HitFlashChecks {
	private static ClientGameTestContext context;
	private static TestServerContext server;

	private HitFlashChecks() {
	}

	static void run(ClientGameTestContext c, TestServerContext s) {
		context = c;
		server = s;
		for (String command : List.of("difficulty normal", "gamerule spawn_mobs false", "time set day", "gamerule advance_time false",
				"gamemode survival @a", "effect give @a resistance infinite 4 true", "kill @e[type=!player]", "fill ~-4 ~ ~-1 ~4 ~4 ~8 air",
				"fill ~-4 ~-1 ~-1 ~4 ~-1 ~8 stone", "tp @a ~ ~ ~ 0 10")) {
			server.runCommand(command);
		}
		context.waitTicks(20);
		String brain = "NoAI:1b,Silent:1b,PersistenceRequired:1b,Rotation:[180f,0f],attributes:[{id:\"max_health\",base:900}],Health:900f";
		server.runCommand("execute at @p run summon husk ~0.7 ~ ~2.2 {" + brain + ",Tags:[\"plain\"]}");
		server.runCommand("execute at @p run summon husk ~-0.7 ~ ~2.2 {" + brain + ",Tags:[\"armored\"],equipment:{head:{id:diamond_helmet},"
				+ "chest:{id:diamond_chestplate,components:{enchantments:{protection:4}}},legs:{id:netherite_leggings,components:{trim:{pattern:sentry,material:gold}}},feet:{id:diamond_boots}}}");
		context.waitTicks(20);
		context.takeScreenshot("0-before");

		// The four lengths, chosen with the real key. It starts at 0.3 s.
		check(HitFlash.ticks() == 6, "starts at 0.3 seconds");
		for (int expected : List.of(6, 10, 2, 4)) {
			check(HitFlash.ticks() == expected, "setting is " + expected / 20.0 + " s");
			hit(false);
			String seen = watch(false);
			check(lasts(seen, expected), "a hit flashes dark red for " + expected / 20.0 + " s, then nothing (" + seen + ")");
			context.getInput().pressKey(options -> HitFlash.lengthKey);
			context.waitTicks(2);
			if (expected == 6) {
				context.takeScreenshot("1-setting-changed");
			}
		}
		check(HitFlash.ticks() == 6, "the key goes round to 0.3 s again");

		// What it looks like, next to the game's own red.
		hit(false);
		hit(true);
		context.waitTicks(3);
		context.takeScreenshot("2-you-hit-them");
		context.waitTicks(30);
		server.runCommand("damage @e[tag=plain,limit=1] 1 minecraft:cactus");
		server.runCommand("damage @e[tag=armored,limit=1] 1 minecraft:cactus");
		context.waitTicks(3);
		context.takeScreenshot("3-other-damage");
		context.waitTicks(30);

		// Only your hits.
		server.runCommand("damage @e[tag=plain,limit=1] 1 minecraft:cactus");
		String other = watch(false);
		check(other.matches("R{8,10}"), "other damage keeps the game's own red (" + other + ")");

		// Someone else's damage right after yours goes back to the normal red.
		hit(false);
		context.waitTicks(25);
		server.runCommand("damage @e[tag=plain,limit=1] 1 minecraft:mob_attack by @e[tag=armored,limit=1]");
		other = watch(false);
		check(other.matches("R{8,10}"), "a mob's hit keeps the game's own red (" + other + ")");

		// A server that doesn't say who did it: yours if you just swung at it.
		context.runOnClient(mc -> {
			((FlashingEntity) mob(mc, false)).hitflash$swungAt();
			mob(mc, false).handleDamageEvent(mc.level.damageSources().generic());
		});
		other = watch(false);
		check(lasts(other, 6), "a hit without a name counts right after your swing (" + other + ")");

		// No damage, no flash.
		server.runCommand("execute as @e[tag=plain] run data merge entity @s {Invulnerable:1b}");
		context.waitTicks(5);
		hit(false);
		other = watch(false);
		check(other.isEmpty(), "a hit that does nothing doesn't flash (" + other + ")");

		// A killing blow stays dark red while it falls over.
		server.runCommand("execute as @e[tag=armored] run data merge entity @s {Health:0.01f}");
		context.waitTicks(5);
		hit(true);
		context.waitFor(mc -> mob(mc, true).deathTime > 10);
		check(look(true) == 'D', "a mob you kill stays dark red while it falls over");
		context.takeScreenshot("4-killed");
		context.waitTicks(10);
	}

	/** Hits a mob the way a click does, and waits for the server's answer. */
	private static void hit(boolean armored) {
		context.runOnClient(mc -> mc.gameMode.attack(mc.player, mob(mc, armored)));
	}

	/** One letter per tick from the first flash on: D = dark red, R = the game's red. */
	private static String watch(boolean armored) {
		StringBuilder seen = new StringBuilder();
		for (int i = 0; i < 30; i++) {
			context.waitTick();
			seen.append(look(armored));
		}
		return seen.toString().strip();
	}

	/** The flash can already be on screen just before the first tick we look at, so one tick less is fine; more isn't. */
	private static boolean lasts(String seen, int ticks) {
		return seen.matches("D{" + (ticks - 1) + "," + ticks + "}");
	}

	/** What the game would draw this mob with right now. */
	private static char look(boolean armored) {
		return context.computeOnClient(mc -> {
			LivingEntity mob = mob(mc, armored);
			LivingEntityRenderState state = (LivingEntityRenderState) mc.getEntityRenderDispatcher().extractEntity(mob, 1.0F);
			int row = LivingEntityRenderer.getOverlayCoords(state, 0) >> 16;
			boolean dark = ((FlashingState) state).hitflash$isFlashing();
			if (dark != (row == HitFlash.OVERLAY_ROW) || dark && !state.hasRedOverlay) {
				throw new AssertionError("FAILED: dark red state and colour don't match");
			}
			return dark ? 'D' : row == OverlayTexture.RED_OVERLAY_V ? 'R' : ' ';
		});
	}

	private static LivingEntity mob(Minecraft mc, boolean armored) {
		List<LivingEntity> found = new ArrayList<>();
		mc.level.entitiesForRendering().forEach(e -> {
			if (e instanceof LivingEntity mob && e != mc.player && mob.getArmorValue() > 5 == armored) {
				found.add(mob);
			}
		});
		return found.getFirst();
	}

	private static void check(boolean condition, String what) {
		if (!condition) {
			throw new AssertionError("FAILED: " + what);
		}
		System.out.println("[hitflash-test] PASS: " + what);
	}
}
