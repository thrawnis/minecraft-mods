package mods.pearlhighlighter.test;

import mods.pearlhighlighter.PearlHighlighter;
import net.fabricmc.fabric.api.client.gametest.v1.context.ClientGameTestContext;
import net.fabricmc.fabric.api.client.gametest.v1.context.TestServerContext;
import net.minecraft.client.Minecraft;
import net.minecraft.client.renderer.entity.state.EntityRenderState;
import net.minecraft.server.level.ServerLevel;
import net.minecraft.server.level.ServerPlayer;
import net.minecraft.world.entity.Entity;
import net.minecraft.world.entity.LivingEntity;
import net.minecraft.world.entity.projectile.throwableitemprojectile.ThrownEnderpearl;
import net.minecraft.world.item.ItemStack;
import net.minecraft.world.item.Items;
import net.minecraft.world.phys.AABB;

import java.awt.image.BufferedImage;
import java.io.IOException;
import java.io.UncheckedIOException;
import java.util.List;

import javax.imageio.ImageIO;

/**
 * In-game checks. Only one game client can run here, so a villager stands in for the opponent: the server spawns
 * its pearls and tells the game who threw them, exactly as for a player's.
 */
@SuppressWarnings("UnstableApiUsage")
final class PearlHighlighterChecks {
	private PearlHighlighterChecks() {}

	static void run(ClientGameTestContext context, TestServerContext server) {
		server.runCommand("gamerule spawn_monsters false");
		server.runCommand("time set day");
		server.runCommand("gamerule advance_time false");
		server.runCommand("gamemode creative @a");
		server.runCommand("execute at @p run fill ~-6 ~ ~-2 ~6 ~5 ~12 air");
		server.runCommand("execute at @p run fill ~-6 ~-1 ~-2 ~6 ~-1 ~12 stone");
		server.runCommand("execute as @p at @p run tp @s ~ ~ ~ 0 0");
		server.runCommand("execute at @p run summon villager ~2 ~ ~6 {NoAI:1b,Silent:1b,Tags:[\"opponent\"]}");
		context.waitTicks(20);

		// Still in the air in front of you, so it can be looked at.
		pearl(server, Thrower.OPPONENT, -0.5, 4);
		pearl(server, Thrower.YOU, 0.5, 4);
		context.waitTicks(10);
		check(pearls(context) == 2, "both pearls are there");
		check(red(context) == 1, "only the opponent's pearl is red");
		int near = redPixels(context, "1-opponent-left-yours-right");
		check(near > 500, "it's bright red on the screen: " + near + " pixels");

		server.runCommand("time set midnight");
		context.waitTicks(10);
		int night = redPixels(context, "2-at-night");
		check(night == near, "just as bright at night: " + night);
		server.runCommand("time set day");

		server.runCommand("execute at @p run fill ~-3 ~ ~2 ~3 ~4 ~2 stone");
		context.waitTicks(10);
		check(redPixels(context, "3-behind-a-wall") == 0, "not visible through a wall");
		server.runCommand("execute at @p run fill ~-3 ~ ~2 ~3 ~4 ~2 air");
		context.waitTicks(10);
		check(redPixels(context, "3-wall-gone") == near, "back without the wall");

		server.runCommand("team add mates");
		server.runCommand("team join mates @p");
		server.runCommand("team join mates @e[tag=opponent]");
		context.waitTicks(10);
		check(red(context) == 0 && redPixels(context, "3-team-mate") == 0, "a team-mate's pearl isn't red");
		server.runCommand("team remove mates");
		context.waitTicks(10);
		check(red(context) == 1, "red again when the team is gone");
		server.runCommand("kill @e[type=ender_pearl]");
		context.waitTicks(10);

		pearl(server, Thrower.UNKNOWN, 0, 4);
		context.waitTicks(10);
		check(red(context) == 1, "a pearl from someone too far away to see is red");
		server.runCommand("kill @e[type=ender_pearl]");
		context.waitTicks(10);

		// Really thrown ones: yours with the use key, the opponent's flying the way the game throws them.
		server.runCommand("item replace entity @p weapon.mainhand with ender_pearl");
		server.runCommand("execute as @p at @s run tp @s ~ ~ ~ 0 -60");
		context.waitTicks(10);
		context.getInput().holdKeyFor(o -> o.keyUse, 1);
		context.waitTicks(4);
		check(pearls(context) == 1 && red(context) == 0, "the pearl you throw stays normal");
		server.runCommand("kill @e[type=ender_pearl]");
		server.runCommand("execute as @p at @s run tp @s ~ ~ ~ 0 0");
		context.waitTicks(10);
		server.runOnServer(s -> {
			ServerPlayer you = s.getPlayerList().getPlayers().getFirst();
			LivingEntity opponent = thrower(you, Thrower.OPPONENT);
			ThrownEnderpearl pearl = new ThrownEnderpearl(you.level(), opponent, new ItemStack(Items.ENDER_PEARL));
			pearl.shootFromRotation(opponent, -60, 90, 0, 1.0F, 0);
			you.level().addFreshEntity(pearl);
		});
		context.waitTicks(5);
		check(red(context) == 1 && redPixels(context, "4-flying") > 100, "a flying opponent's pearl is red");
		server.runCommand("kill @e[type=ender_pearl]");
		context.waitTicks(10);

		pearl(server, Thrower.OPPONENT, 0, 45);
		pearl(server, Thrower.YOU, 4, 45);
		context.waitTicks(10);
		int far = redPixels(context, "5-45-blocks-away");
		check(far > 60, "easy to see from 45 blocks away: " + far + " pixels");

		server.runCommand("kill @e[type=ender_pearl]");
		server.runCommand("execute at @p run summon snowball ~ ~1.5 ~4 {NoGravity:1b}");
		context.waitTicks(10);
		check(redPixels(context, "6-snowball") == 0, "a snowball stays normal");
	}

	private enum Thrower { YOU, OPPONENT, UNKNOWN }

	private static LivingEntity thrower(ServerPlayer you, Thrower who) {
		return who == Thrower.YOU ? you : you.level().getEntitiesOfClass(LivingEntity.class, new AABB(you.blockPosition()).inflate(20),
				e -> e != you).getFirst();
	}

	private static void pearl(TestServerContext server, Thrower who, double left, double ahead) {
		server.runOnServer(s -> {
			ServerPlayer you = s.getPlayerList().getPlayers().getFirst();
			ServerLevel level = you.level();
			ThrownEnderpearl pearl = new ThrownEnderpearl(level, thrower(you, who), new ItemStack(Items.ENDER_PEARL));
			if (who == Thrower.UNKNOWN) pearl.setOwner((Entity) null);
			pearl.setNoGravity(true);
			pearl.setPos(you.getX() - left, you.getEyeY(), you.getZ() + ahead);
			level.addFreshEntity(pearl);
		});
	}

	private static AABB area(Minecraft mc) {
		return mc.player.getBoundingBox().inflate(40);
	}

	private static List<ThrownEnderpearl> all(Minecraft mc) {
		return mc.level.getEntitiesOfClass(ThrownEnderpearl.class, area(mc));
	}

	/** What the game is about to draw for this entity. */
	private static EntityRenderState state(Minecraft mc, Entity entity) {
		return mc.getEntityRenderDispatcher().extractEntity(entity, 1);
	}

	private static int pearls(ClientGameTestContext context) {
		return context.computeOnClient(mc -> all(mc).size());
	}

	private static long red(ClientGameTestContext context) {
		return context.computeOnClient(mc -> all(mc).stream().filter(p -> ((PearlHighlighter.Marked) state(mc, p)).pearlhighlighter$isRed()).count());
	}

	/** Takes a picture of the screen and counts the bright red pixels in it. */
	private static int redPixels(ClientGameTestContext context, String name) {
		try {
			BufferedImage image = ImageIO.read(context.takeScreenshot(name).toFile());
			int count = 0;
			for (int y = 0; y < image.getHeight() * 3 / 4; y++) { // the hotbar is below that
				for (int x = 0; x < image.getWidth(); x++) {
					int c = image.getRGB(x, y);
					if ((c >> 16 & 255) > 230 && (c >> 8 & 255) < 40 && (c & 255) < 40) count++;
				}
			}
			return count;
		} catch (IOException e) {
			throw new UncheckedIOException(e);
		}
	}

	private static void check(boolean ok, String what) {
		if (!ok) throw new AssertionError("FAILED: " + what);
		System.out.println("[pearlhighlighter-test] PASS: " + what);
	}
}
