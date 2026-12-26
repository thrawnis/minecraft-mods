package esctest;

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

/** Solves every escape room like a player: walking, looking and right-clicking, typing codes in the keypad. */
@SuppressWarnings("UnstableApiUsage")
public class EscTest implements FabricClientGameTest {
	static final String[] SETTINGS = {"gamerule fall_damage false", "gamerule keep_inventory true", "gamerule spawn_mobs false",
			"gamerule spawn_monsters false", "gamerule spawn_phantoms false", "gamerule spawn_patrols false",
			"gamerule spawn_wandering_traders false", "gamerule advance_time false", "gamerule advance_weather false",
			"time set day", "weather clear", "difficulty peaceful", "defaultgamemode adventure", "gamemode adventure @a",
			"gamerule send_command_feedback false"};

	@Override
	public void runTest(ClientGameTestContext context) {
		if (System.getProperty("esctest.verifyworld", "").length() > 0) {
			verifyWorld(context);
			return;
		}
		boolean make = System.getProperty("esctest.makeworld", "").length() > 0;
		TestWorldSave save;
		try (TestSingleplayerContext sp = make ? context.worldBuilder().adjustSettings(s -> s.setName("Escape Rooms")).create() : context.worldBuilder().create()) {
			waitForChunks(sp);
			save = sp.getWorldSave();
		}
		JsonObject sol;
		try {
			Path dps = save.getSaveDirectory().resolve("datapacks");
			Files.createDirectories(dps);
			Files.copy(Path.of(System.getProperty("esctest.zip")), dps.resolve("escape-rooms-datapack.zip"));
			sol = JsonParser.parseString(Files.readString(Path.of(System.getProperty("esctest.route")))).getAsJsonObject();
		} catch (Exception e) {
			throw new RuntimeException(e);
		}
		try (TestSingleplayerContext sp = save.open()) {
			waitForChunks(sp);
			TestServerContext server = sp.getServer();
			for (String c : SETTINGS) server.runCommand(c);
			server.runCommand("execute as @p at @p run function esc:build");
			context.waitFor(mc -> mc.player.getY() > 140, 2400);
			context.waitTicks(60);
			waitForChunks(sp);
			check(server.computeOnServer(s -> s.getCommandStorage().get(net.minecraft.resources.Identifier.fromNamespaceAndPath("esc", "state")).contains("built")), "rooms built");
			if (make) {
				server.runCommand("execute as @p at @p run setworldspawn ~ ~ ~ -90");
				context.takeScreenshot("world-spawn");
			}
			solve(context, server, sol, make);
		}
		if (make) {
			try {
				Path out = Path.of(System.getProperty("esctest.makeworld"));
				Files.createDirectories(out.getParent());
				try (var zip = new java.util.zip.ZipOutputStream(Files.newOutputStream(out)); var walk = Files.walk(save.getSaveDirectory())) {
					for (Path f : (Iterable<Path>) walk::iterator) {
						if (Files.isDirectory(f) || f.getFileName().toString().equals("session.lock")) continue;
						String name = "Escape Rooms/" + save.getSaveDirectory().relativize(f).toString().replace('\\', '/');
						zip.putNextEntry(new java.util.zip.ZipEntry(name));
						Files.copy(f, zip);
						zip.closeEntry();
					}
				}
				System.out.println("[esctest] wrote " + out);
			} catch (Exception e) {
				throw new RuntimeException(e);
			}
		}
	}

	static void solve(ClientGameTestContext context, TestServerContext server, JsonObject sol, boolean make) {
		BlockPos origin = server.computeOnServer(s -> {
			Marker m = (Marker) s.overworld().getEntities(EntityTypeTest.forClass(Marker.class), e -> e.entityTags().contains("esc_origin")).get(0);
			return m.blockPosition();
		});
		System.out.println("[esctest] origin " + origin);
		check(slotOf(context, "Hint (+30 s)") == 7 && slotOf(context, "Restart from the lobby") == 8, "got the Hint and Restart items");
		if (!make) context.takeScreenshot("lobby");
		var in = context.getInput();
		int rooms = sol.get("rooms").getAsInt();
		for (JsonElement el : sol.getAsJsonArray("steps")) {
			JsonObject s = el.getAsJsonObject();
			String t = s.get("t").getAsString();
			Vec3 at = s.has("at") ? abs(origin, s.getAsJsonArray("at")) : null;
			switch (t) {
				case "walk" -> walkTo(context, abs(origin, s.getAsJsonArray("p")));
				case "check_room" -> check(score(server, "esc_cp") == 1 && score(server, "esc_run") == 1, "walking into room 1 starts the timer");
				case "use_block" -> { select(context, 0); lookAt(context, at); in.pressKey(o -> o.keyUse); context.waitTicks(4); }
				case "shot" -> { lookAt(context, at); context.waitTicks(10); if (!make) context.takeScreenshot(s.get("name").getAsString()); }
				case "use_frame" -> {
					select(context, 0);
					lookAt(context, at);
					for (int k = 0; k < s.get("times").getAsInt(); k++) { in.pressKey(o -> o.keyUse); context.waitTicks(5); }
				}
				case "place" -> {
					int slot = slotOfItem(context, net.minecraft.world.item.Items.REDSTONE);
					check(slot >= 0, "have redstone dust");
					select(context, slot);
					lookAt(context, at);
					in.pressKey(o -> o.keyUse);
					context.waitTicks(4);
				}
				case "key" -> {
					int room = s.get("room").getAsInt();
					context.waitTicks(5);
					int slot = slotOf(context, "Key " + room);
					check(slot >= 0, "room " + room + ": puzzle solved, got Key " + room);
					if (!make) context.takeScreenshot("room-" + room + "-solved");
					// to the door and use the key
					Vec3 door = abs(origin, s.getAsJsonArray("door"));
					walkTo(context, door);
					select(context, slot);
					lookAt(context, door.add(1, 0.5, 0));
					in.pressKey(o -> o.keyUse);
					context.waitTicks(5);
					check(score(server, "esc_cp") == room + 1 && slotOf(context, "Key " + room) < 0, "Key " + room + " opened the door: in room " + (room + 1));
					select(context, 0);
				}
				case "dialog" -> {
					context.waitTicks(5);
					String screen = context.computeOnClient(EscTest::openScreen);
					if (!make) context.takeScreenshot("keypad-room-" + score(server, "esc_cp"));
					check(screen.toLowerCase().contains("dialog"), "the keypad button opens the keypad (" + screen + ")");
					context.setScreen(() -> null);
					context.waitTicks(2);
				}
				case "code" -> {
					int v = s.get("value").getAsInt();
					// what the keypad's Enter button sends
					context.runOnClient(mc -> mc.player.connection.sendCommand("trigger esc_code set " + v));
					context.waitTicks(5);
				}
				case "hint" -> {
					int before = score(server, "esc_time");
					select(context, 7);
					in.pressKey(o -> o.keyUse);
					context.waitTicks(3);
					select(context, 0);
					check(score(server, "esc_hints") == 1 && score(server, "esc_time") >= before + 20 * sol.get("penalty").getAsInt(),
							"the Hint item gives a hint and adds " + sol.get("penalty").getAsInt() + " s");
				}
				case "finish" -> {
					context.waitTicks(10);
					check(score(server, "esc_cp") == rooms + 1 && score(server, "esc_run") == 0, "the vault code opens the vault: escaped, timer stopped");
					check(score(server, "esc_best") > 0, "best time recorded: " + score(server, "esc_best") / 20 + " s");
					check(slotOfItem(context, net.minecraft.world.item.Items.NETHER_STAR) >= 0, "got the trophy");
					if (!make) context.takeScreenshot("escaped");
				}
				default -> throw new AssertionError("unknown step " + t);
			}
		}
		// Restart from the lobby
		select(context, 8);
		in.pressKey(o -> o.keyUse);
		context.waitTicks(10);
		select(context, 0);
		check(score(server, "esc_cp") == 0 && score(server, "esc_time") == 0, "Restart item: back in the lobby, timer reset");
		check(context.computeOnClient(mc -> mc.player.position()).distanceTo(Vec3.atBottomCenterOf(origin)) < 1.0, "Restart item: at the lobby's centre");
		if (!make) context.takeScreenshot("leaderboard");
		if (make) {
			server.runCommand("scoreboard players reset * esc_board");
			server.runCommand("scoreboard players reset * esc_best");
			server.runCommand("tag @a remove esc_trophy");
			server.runCommand("clear @a nether_star");
			server.runCommand("execute as @a run function esc:restart");
			context.waitTicks(20);
		}
	}

	static Vec3 abs(BlockPos origin, JsonArray a) {
		return new Vec3(origin.getX() + a.get(0).getAsDouble(), origin.getY() + a.get(1).getAsDouble(), origin.getZ() + a.get(2).getAsDouble());
	}

	static void select(ClientGameTestContext context, int slot) {
		context.runOnClient(mc -> mc.player.getInventory().setSelectedSlot(slot));
		context.waitTicks(2);
	}

	static int slotOf(ClientGameTestContext context, String name) {
		return context.computeOnClient(mc -> {
			for (int i = 0; i < 9; i++) if (mc.player.getInventory().getItem(i).getHoverName().getString().equals(name)) return i;
			return -1;
		});
	}

	static int slotOfItem(ClientGameTestContext context, net.minecraft.world.item.Item item) {
		return context.computeOnClient(mc -> {
			for (int i = 0; i < 9; i++) if (mc.player.getInventory().getItem(i).is(item)) return i;
			return -1;
		});
	}

	static void lookAt(ClientGameTestContext context, Vec3 at) {
		context.runOnClient(mc -> {
			var p = mc.player;
			Vec3 eye = p.getEyePosition();
			double dx = at.x - eye.x, dy = at.y - eye.y, dz = at.z - eye.z;
			float yaw = (float) (Math.toDegrees(Math.atan2(dz, dx)) - 90.0);
			float pitch = (float) -Math.toDegrees(Math.atan2(dy, Math.hypot(dx, dz)));
			p.setYRot(yaw); p.yRotO = yaw; p.setXRot(pitch); p.xRotO = pitch;
		});
		context.waitTicks(2);
	}

	static void walkTo(ClientGameTestContext context, Vec3 target) {
		var in = context.getInput();
		for (int t = 0; t < 300; t++) {
			double d = context.computeOnClient(mc -> {
				var pl = mc.player;
				double dx = target.x - pl.getX(), dz = target.z - pl.getZ();
				float yaw = (float) (Math.toDegrees(Math.atan2(dz, dx)) - 90.0);
				pl.setYRot(yaw); pl.yRotO = yaw; pl.setXRot(0);
				return Math.hypot(dx, dz);
			});
			if (d < 0.3) {
				in.releaseKey(o -> o.keyUp);
				context.waitTicks(3);
				return;
			}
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
			try (var zin = new java.util.zip.ZipInputStream(Files.newInputStream(Path.of(System.getProperty("esctest.verifyworld"))))) {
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
			check(slotOf(context, "Restart from the lobby") == 8, "items in the hotbar");
			check(score(server, "esc_best") == 0, "leaderboard is empty");
			context.takeScreenshot("verify-world");
			context.getInput().holdKeyFor(o -> o.keyUp, 40);
			context.waitTicks(5);
			check(score(server, "esc_run") == 1 && score(server, "esc_cp") == 1, "walking into room 1 starts the timer");
		}
	}

	static int score(TestServerContext server, String obj) {
		return server.computeOnServer(s -> s.getScoreboard().getOrCreatePlayerScore(s.getPlayerList().getPlayers().get(0),
				s.getScoreboard().getObjective(obj)).get());
	}

	static void check(boolean ok, String what) {
		if (!ok) throw new AssertionError("FAILED: " + what);
		System.out.println("[esctest] PASS: " + what);
	}

	/** Name of the open screen; the game keeps it in Minecraft or, in newer versions, in Gui. */
	static String openScreen(net.minecraft.client.Minecraft mc) {
		for (Object holder : new Object[] {mc, mc.gui}) {
			for (var f : holder.getClass().getDeclaredFields()) {
				if (f.getType() != net.minecraft.client.gui.screens.Screen.class || !f.getName().equals("screen")) continue;
				try {
					f.setAccessible(true);
					Object screen = f.get(holder);
					return screen == null ? "none" : screen.getClass().getSimpleName();
				} catch (ReflectiveOperationException e) {
					throw new RuntimeException(e);
				}
			}
		}
		throw new AssertionError("can't tell which screen is open");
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
