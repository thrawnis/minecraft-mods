package mztest;

import java.nio.file.Files;
import java.nio.file.Path;

import com.google.gson.JsonArray;
import com.google.gson.JsonElement;
import com.google.gson.JsonObject;
import com.google.gson.JsonParser;

import net.fabricmc.fabric.api.client.gametest.v1.FabricClientGameTest;
import net.fabricmc.fabric.api.client.gametest.v1.context.ClientGameTestContext;
import net.fabricmc.fabric.api.client.gametest.v1.context.TestServerContext;
import net.fabricmc.fabric.api.client.gametest.v1.context.TestSingleplayerContext;
import net.fabricmc.fabric.api.client.gametest.v1.world.TestWorldSave;
import net.minecraft.core.BlockPos;
import net.minecraft.world.level.entity.EntityTypeTest;
import net.minecraft.world.entity.Marker;
import net.minecraft.world.phys.Vec3;

/** Climbs the whole Maze Tower with movement keys and mouse-look only, following the generator's route. */
@SuppressWarnings("UnstableApiUsage")
public class MzTest implements FabricClientGameTest {
	static final String[] SETTINGS = {"gamerule fall_damage false", "gamerule keep_inventory true", "gamerule spawn_mobs false",
			"gamerule spawn_monsters false", "gamerule spawn_phantoms false", "gamerule spawn_patrols false",
			"gamerule spawn_wandering_traders false", "gamerule advance_time false", "gamerule advance_weather false",
			"time set day", "weather clear", "difficulty peaceful", "defaultgamemode adventure", "gamemode adventure @a"};

	@Override
	public void runTest(ClientGameTestContext context) {
		if (System.getProperty("mztest.verifyworld", "").length() > 0) {
			verifyWorld(context);
			return;
		}
		boolean make = System.getProperty("mztest.makeworld", "").length() > 0;
		TestWorldSave save;
		try (TestSingleplayerContext sp = make ? context.worldBuilder().adjustSettings(s -> s.setName("Maze Tower")).create() : context.worldBuilder().create()) {
			waitForChunks(sp);
			save = sp.getWorldSave();
		}
		JsonObject route;
		try {
			Path dps = save.getSaveDirectory().resolve("datapacks");
			Files.createDirectories(dps);
			Files.copy(Path.of(System.getProperty("mztest.zip")), dps.resolve("maze-tower-datapack.zip"));
			route = JsonParser.parseString(Files.readString(Path.of(System.getProperty("mztest.route")))).getAsJsonObject();
		} catch (Exception e) {
			throw new RuntimeException(e);
		}
		try (TestSingleplayerContext sp = save.open()) {
			waitForChunks(sp);
			TestServerContext server = sp.getServer();
			for (String c : SETTINGS) server.runCommand(c);
			server.runCommand("execute as @p at @p run function mz:build");
			context.waitFor(mc -> mc.player.getY() > 140, 2400);
			context.waitTicks(60);
			waitForChunks(sp);
			check(server.computeOnServer(s -> s.getCommandStorage().get(net.minecraft.resources.Identifier.fromNamespaceAndPath("mz", "state")).contains("built")), "tower built");
			if (make) {
				server.runCommand("execute as @p at @p run setworldspawn ~ ~ ~ 180");
				context.takeScreenshot("world-spawn");
			}
			climb(context, sp, server, route, make);
		}
		if (make) {
			try {
				Path out = Path.of(System.getProperty("mztest.makeworld"));
				Files.createDirectories(out.getParent());
				try (var zip = new java.util.zip.ZipOutputStream(Files.newOutputStream(out)); var walk = Files.walk(save.getSaveDirectory())) {
					for (Path f : (Iterable<Path>) walk::iterator) {
						if (Files.isDirectory(f) || f.getFileName().toString().equals("session.lock")) continue;
						String name = "Maze Tower/" + save.getSaveDirectory().relativize(f).toString().replace('\\', '/');
						zip.putNextEntry(new java.util.zip.ZipEntry(name));
						Files.copy(f, zip);
						zip.closeEntry();
					}
				}
				System.out.println("[mztest] wrote " + out);
			} catch (Exception e) {
				throw new RuntimeException(e);
			}
		}
	}

	static void climb(ClientGameTestContext context, TestSingleplayerContext sp, TestServerContext server, JsonObject route, boolean make) {
		BlockPos origin = server.computeOnServer(s -> {
			Marker m = (Marker) s.overworld().getEntities(EntityTypeTest.forClass(Marker.class), e -> e.entityTags().contains("mz_origin")).get(0);
			return m.blockPosition();
		});
		System.out.println("[mztest] origin " + origin);
		check(context.computeOnClient(mc -> mc.player.getInventory().getItem(8).getHoverName().getString()).equals("Restart the tower"), "got the Restart item");
		check(context.computeOnClient(mc -> mc.player.getInventory().getItem(7).getHoverName().getString()).equals("Back to this floor's start"), "got the Back item");
		if (!make) context.takeScreenshot("lobby");
		var in = context.getInput();
		int floors = route.get("floors").getAsInt();
		int lastFloor = 0;
		long t0 = System.currentTimeMillis();
		boolean backTested = false;
		for (JsonElement el : route.getAsJsonArray("route")) {
			JsonObject s = el.getAsJsonObject();
			JsonArray p = s.getAsJsonArray("p");
			Vec3 target = new Vec3(origin.getX() + p.get(0).getAsDouble(), origin.getY() + p.get(1).getAsDouble(), origin.getZ() + p.get(2).getAsDouble());
			int floor = s.has("floor") ? s.get("floor").getAsInt() : 0;
			walkTo(context, target, s.get("t").getAsString().equals("ladder") ? 0.2 : 0.45);
			if (floor != lastFloor) {
				// first step on a new floor: it's your checkpoint now
				if (floor >= 1) {
					context.waitTicks(2);
					check(score(server, "mz_cp") == floor && score(server, "mz_run") == 1, "reached floor " + floor + " (checkpoint " + score(server, "mz_cp") + ", run " + score(server, "mz_run") + ")");
					if (!make) context.takeScreenshot("floor-" + floor);
				}
				lastFloor = floor;
			}
			if (s.get("t").getAsString().equals("ladder")) {
				JsonArray w = s.getAsJsonArray("wall");
				double topY = origin.getY() + s.get("top").getAsDouble();
				JsonArray off = s.getAsJsonArray("off");
				Vec3 offv = new Vec3(origin.getX() + off.get(0).getAsDouble(), topY, origin.getZ() + off.get(1).getAsDouble());
				float yaw = (float) (Math.toDegrees(Math.atan2(w.get(1).getAsDouble(), w.get(0).getAsDouble())) - 90.0);
				context.runOnClient(mc -> { mc.player.setYRot(yaw); mc.player.yRotO = yaw; mc.player.setXRot(-30); });
				in.holdKey(o -> o.keyUp);
				int t = 0;
				while (context.computeOnClient(mc -> mc.player.getY()) < topY - 0.2 && t++ < 200) context.waitTick();
				in.releaseKey(o -> o.keyUp);
				check(t < 200, "climbed the ladder to y " + topY + " (at " + context.computeOnClient(mc -> mc.player.position()) + ")");
				// step off the top onto the next floor
				for (int k = 0; k < 60; k++) {
					context.runOnClient(mc -> {
						var pl = mc.player;
						float y2 = (float) (Math.toDegrees(Math.atan2(offv.z - pl.getZ(), offv.x - pl.getX())) - 90.0);
						pl.setYRot(y2); pl.yRotO = y2; pl.setXRot(0);
					});
					in.holdKey(o -> o.keyUp);
					in.holdKey(o -> o.keyJump);
					context.waitTick();
					in.releaseKey(o -> o.keyJump);
					boolean on = context.computeOnClient(mc -> mc.player.onGround() && mc.player.getY() >= topY - 0.01);
					if (on) break;
				}
				in.releaseKey(o -> o.keyUp);
				check(context.computeOnClient(mc -> mc.player.onGround() && mc.player.getY() >= topY - 0.01), "stepped off the ladder onto the next floor");
				context.waitTicks(3);
				if (!backTested) {
					// the Back item takes you to your floor's start (where you are now)
					backTested = true;
					in.pressKey(o -> o.keyHotbarSlots[7]);
					context.waitTicks(3);
					in.pressKey(o -> o.keyUse);
					context.waitTicks(3);
					Vec3 now = context.computeOnClient(mc -> mc.player.position());
					check(now.distanceTo(offv) < 1.0, "Back item: at this floor's start (" + now + " vs " + offv + ")");
					in.pressKey(o -> o.keyHotbarSlots[0]);
				}
			}
		}
		walkTo(context, null, 0);
		context.waitTicks(10);
		System.out.println("[mztest] climbed in " + (System.currentTimeMillis() - t0) / 1000 + " s real time; game time " + score(server, "mz_time") / 20 + " s");
		check(score(server, "mz_cp") == floors, "on the top floor");
		check(score(server, "mz_run") == 0 && score(server, "mz_best") > 0, "finished: timer stopped, best time " + score(server, "mz_best") + " ticks");
		check(context.computeOnClient(mc -> mc.player.getInventory().contains(st -> st.is(net.minecraft.world.item.Items.NETHER_STAR))), "got the trophy");
		if (!make) context.takeScreenshot("finish");
		// the Restart item takes you back to the lobby with the timer reset (looking at the sky, not at a sign)
		context.runOnClient(mc -> { mc.player.setXRot(-90); mc.player.xRotO = -90; });
		in.pressKey(o -> o.keyHotbarSlots[8]);
		context.waitTicks(3);
		in.pressKey(o -> o.keyUse);
		context.waitTicks(10);
		check(score(server, "mz_cp") == 0 && score(server, "mz_time") == 0, "Restart item: back in the lobby");
		check(context.computeOnClient(mc -> mc.player.position()).distanceTo(Vec3.atBottomCenterOf(origin)) < 1.0, "Restart item: at the lobby centre");
		if (!make) context.takeScreenshot("leaderboard");
		in.pressKey(o -> o.keyHotbarSlots[0]);
		{
			// views of the tower for the README: from outside, and down onto the open top floor
			int ox = origin.getX(), oy = origin.getY(), oz = origin.getZ();
			server.runCommand("gamemode spectator @p");
			for (String[] v : new String[][] {{"" + (ox + 55), "" + (oy + 30), "" + (oz - 10), "125", "18", "outside"},
					{"" + (ox), "" + (oy + 75), "" + (oz - 50), "180", "70", "top-floor"}}) {
				server.runCommand("tp @p " + v[0] + " " + v[1] + " " + v[2] + " " + v[3] + " " + v[4]);
				context.waitTicks(60);
				context.takeScreenshot("view-" + v[5]);
			}
			server.runCommand("gamemode adventure @p");
		}
		if (make) {
			// the ready-made world keeps a clean leaderboard
			server.runCommand("scoreboard players reset * mz_board");
			server.runCommand("scoreboard players reset * mz_best");
			server.runCommand("tag @a remove mz_trophy");
			server.runCommand("clear @a nether_star");
			server.runCommand("function mz:restart");
			server.runCommand("execute as @a run function mz:restart");
			context.waitTicks(20);
		}
	}

	/** Walk (no sprint) to the target, steering with the mouse; null = just stop. */
	static void walkTo(ClientGameTestContext context, Vec3 target, double within) {
		var in = context.getInput();
		if (target == null) {
			in.releaseKey(o -> o.keyUp);
			return;
		}
		for (int t = 0; t < 400; t++) {
			double d = context.computeOnClient(mc -> {
				var pl = mc.player;
				double dx = target.x - pl.getX(), dz = target.z - pl.getZ();
				float yaw = (float) (Math.toDegrees(Math.atan2(dz, dx)) - 90.0);
				pl.setYRot(yaw); pl.yRotO = yaw; pl.setXRot(0);
				return Math.hypot(dx, dz);
			});
			if (d < within) return;
			in.holdKey(o -> o.keyUp);
			context.waitTick();
		}
		in.releaseKey(o -> o.keyUp);
		throw new AssertionError("FAILED: stuck walking to " + target + " (at " + context.computeOnClient(mc -> mc.player.position()) + ")");
	}

	/** Opens the released world zip like a player would and checks it starts in the lobby. */
	static void verifyWorld(ClientGameTestContext context) {
		TestWorldSave save;
		try (TestSingleplayerContext sp = context.worldBuilder().create()) {
			save = sp.getWorldSave();
		}
		try {
			Path dir = save.getSaveDirectory();
			try (var walk = Files.walk(dir)) {
				walk.sorted(java.util.Comparator.reverseOrder()).filter(f -> !f.equals(dir)).forEach(f -> f.toFile().delete());
			}
			try (var zin = new java.util.zip.ZipInputStream(Files.newInputStream(Path.of(System.getProperty("mztest.verifyworld"))))) {
				for (var e = zin.getNextEntry(); e != null; e = zin.getNextEntry()) {
					Path f = dir.resolve(e.getName().substring(e.getName().indexOf('/') + 1));
					Files.createDirectories(f.getParent());
					Files.copy(zin, f);
				}
			}
		} catch (Exception e) {
			throw new RuntimeException(e);
		}
		answerQuestions();
		try (TestSingleplayerContext sp = save.open()) {
			waitForChunks(sp);
			context.waitTicks(40);
			TestServerContext server = sp.getServer();
			check(context.computeOnClient(mc -> mc.player.getY() > 149), "you start up in the lobby (y=" + context.computeOnClient(mc -> mc.player.getY()) + ")");
			check(context.computeOnClient(mc -> mc.gameMode.getPlayerMode().getName()).equals("adventure"), "adventure mode");
			check(context.computeOnClient(mc -> mc.player.getInventory().getItem(8).getHoverName().getString()).equals("Restart the tower"), "items in the hotbar");
			check(score(server, "mz_best") == 0, "leaderboard is empty");
			context.takeScreenshot("verify-world");
			// walk over the bridge into the maze: the timer starts
			context.getInput().holdKeyFor(o -> o.keyUp, 200);
			context.waitTicks(5);
			check(score(server, "mz_run") == 1 && score(server, "mz_cp") == 1, "walking into the maze starts the timer on floor 1");
		}
	}

	static int score(TestServerContext server, String obj) {
		return server.computeOnServer(s -> s.getScoreboard().getOrCreatePlayerScore(s.getPlayerList().getPlayers().get(0),
				s.getScoreboard().getObjective(obj)).get());
	}

	static void check(boolean ok, String what) {
		if (!ok) throw new AssertionError("FAILED: " + what);
		System.out.println("[mztest] PASS: " + what);
	}

	/** The Fabric API call for this was renamed in 26.2. */
	static void waitForChunks(TestSingleplayerContext sp) {
		try {
			Object view;
			try {
				view = TestSingleplayerContext.class.getMethod("getClientLevel").invoke(sp);
			} catch (NoSuchMethodException e) {
				view = TestSingleplayerContext.class.getMethod("getConnection").invoke(sp);
			}
			for (var m : view.getClass().getMethods()) {
				if (m.getName().equals("waitForChunksRender") && m.getParameterCount() == 0) {
					m.setAccessible(true);
					m.invoke(view);
					return;
				}
			}
			throw new AssertionError("no waitForChunksRender in " + view.getClass());
		} catch (ReflectiveOperationException e) {
			throw new RuntimeException(e);
		}
	}

	/** Opening a world from an older version asks something first: print it and press the first button, like a player. */
	static void answerQuestions() {
		net.fabricmc.fabric.api.client.event.lifecycle.v1.ClientTickEvents.END_CLIENT_TICK.register(mc -> {
			if (mc.level != null || mc.getWindow() == null) return;
			for (Object holder : new Object[] {mc, mc.gui}) {
				for (var f : holder.getClass().getDeclaredFields()) {
					if (f.getType() != net.minecraft.client.gui.screens.Screen.class || !f.getName().equals("screen")) continue;
					try {
						f.setAccessible(true);
						if (!(f.get(holder) instanceof net.minecraft.client.gui.screens.ConfirmScreen screen)) continue;
						System.out.println("[question] " + screen.getNarrationMessage().getString());
						for (var c : screen.children()) {
							if (c instanceof net.minecraft.client.gui.components.Button b) {
								System.out.println("[question] pressing: " + b.getMessage().getString());
								b.onPress(null);
								return;
							}
						}
					} catch (ReflectiveOperationException e) {
						throw new RuntimeException(e);
					}
				}
			}
		});
	}
}
