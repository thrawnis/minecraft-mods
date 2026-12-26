package pktest;

import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.HashSet;
import java.util.List;
import java.util.Set;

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

/** Plays the whole course with only movement keys (forward, sprint, jump) and mouse-look. */
@SuppressWarnings("UnstableApiUsage")
public class PkTest implements FabricClientGameTest {
	record Node(List<BlockPos> blocks, BlockPos entry, String kind, String tpl, Vec3 via, String seg) {}

	@Override
	public void runTest(ClientGameTestContext context) {
		if (System.getProperty("pktest.verifyworld", "").length() > 0) {
			verifyWorld(context);
			return;
		}
		if (System.getProperty("pktest.makeworld", "").length() > 0) {
			makeWorld(context);
			return;
		}
		TestWorldSave save;
		try (TestSingleplayerContext sp = context.worldBuilder().create()) {
			waitForChunks(sp);
			save = sp.getWorldSave();
		}
		JsonObject path;
		try {
			Path dps = save.getSaveDirectory().resolve("datapacks");
			Files.createDirectories(dps);
			Files.copy(Path.of(System.getProperty("pktest.zip")), dps.resolve("ptw.zip"));
			path = JsonParser.parseString(Files.readString(Path.of(System.getProperty("pktest.path")))).getAsJsonObject();
		} catch (Exception e) {
			throw new RuntimeException(e);
		}
		try (TestSingleplayerContext sp = save.open()) {
			waitForChunks(sp);
			TestServerContext server = sp.getServer();
			server.runCommand("gamerule fall_damage false");
			server.runCommand("difficulty peaceful");
			server.runCommand("gamerule advance_time false");
			server.runCommand("time set day");
			server.runCommand("gamemode adventure @a");
			server.runCommand("execute as @p at @p run function ptw:build");
			context.waitFor(mc -> mc.player.getY() > 150, 6000);
			context.waitTicks(40);
			waitForChunks(sp);
			BlockPos origin = server.computeOnServer(s -> {
				Marker m = (Marker) s.overworld().getEntities(EntityTypeTest.forClass(Marker.class), e -> e.entityTags().contains("ptw_origin")).get(0);
				return m.blockPosition();
			});
			System.out.println("[pktest] origin " + origin);
			check(context.computeOnClient(mc -> mc.player.getInventory().getItem(7).getHoverName().getString()).equals("Back to checkpoint"), "got the Back to checkpoint item");
			check(context.computeOnClient(mc -> mc.player.getInventory().getItem(8).getHoverName().getString()).equals("Restart course"), "got the Restart course item");
			context.takeScreenshot("lobby");
			server.runCommand("execute as @p run data get entity @s Inventory[{Slot:8b}]");
			server.runCommand("execute as @p run say test predicate");
			server.runCommand("execute as @p if items entity @s hotbar.8 carrot_on_a_stick[custom_data={ptw:\"restart\"}] run say MATCH exact");
			server.runCommand("execute as @p if items entity @s hotbar.8 carrot_on_a_stick run say MATCH any");

			List<Node> nodes = new ArrayList<>();
			for (JsonElement el : path.getAsJsonArray("nodes")) {
				JsonObject o = el.getAsJsonObject();
				List<BlockPos> bs = new ArrayList<>();
				for (JsonElement b : o.getAsJsonArray("blocks")) bs.add(pos(origin, b.getAsJsonArray()));
				Vec3 via = null;
				if (o.has("via")) {
					JsonArray v = o.getAsJsonArray("via");
					via = new Vec3(origin.getX() + v.get(0).getAsDouble() + 0.5, origin.getY() + v.get(1).getAsDouble() + 1, origin.getZ() + v.get(2).getAsDouble() + 0.5);
				}
				nodes.add(new Node(bs, pos(origin, o.getAsJsonArray("entry")), o.get("kind").getAsString(),
						o.has("tpl") ? o.get("tpl").getAsString() : "", via, o.has("seg") ? o.get("seg").getAsString() : null));
			}

			var in = context.getInput();
			if (Boolean.getBoolean("pktest.quick")) {
				server.runCommand("execute at @e[type=marker,scores={ptw_id=1},limit=1] run tp @p ~ ~ ~");
				context.waitTicks(10);
				context.waitTicks(5);
				for (int k = 0; k < 3; k++) System.out.println("[pktest] q: cp=" + score(server, "ptw_cp") + " run=" + score(server, "ptw_run") + " use=" + score(server, "ptw_use"));
				in.pressKey(o -> o.keyHotbarSlots[8]);
				context.waitTicks(5);
				in.pressKey(o -> o.keyUse);
				for (int k = 0; k < 4; k++) {
					context.waitTick();
					System.out.println("[pktest] q after use: cp=" + score(server, "ptw_cp") + " run=" + score(server, "ptw_run") + " use=" + score(server, "ptw_use")
							+ " pos=" + context.computeOnClient(mc -> mc.player.blockPosition()));
				}
				return;
			}
			if (Boolean.getBoolean("pktest.shots")) {
				// scenery screenshots from the viewpoints in the path file
				int n = 0;
				for (JsonElement el : path.getAsJsonArray("views")) {
					JsonArray v = el.getAsJsonArray();
					if (n++ % Integer.getInteger("pktest.every", 1) != 0) continue;
					server.runCommand(String.format(java.util.Locale.ROOT, "tp @p %d %d %d %.1f %.1f", origin.getX() + v.get(0).getAsInt(),
							origin.getY() + v.get(1).getAsInt(), origin.getZ() + v.get(2).getAsInt(), v.get(3).getAsDouble(), v.get(4).getAsDouble()));
					server.runCommand("gamemode spectator @p");
					context.waitTicks(80);
					waitForChunks(sp);
					String name = "view-" + n + "-" + v.get(5).getAsString().toLowerCase().replace(' ', '-');
					System.out.println("[pktest] screenshot " + context.takeScreenshot(name));
				}
				return;
			}
			if (Boolean.getBoolean("pktest.lab")) {
				// sprint probe: hold forward + sprint on the start platform and watch the speed
				server.runCommand("tp @p ~-3 ~ ~");
				context.waitTicks(5);
				in.holdKey(o -> o.keyUp);
				in.holdKey(o -> o.keySprint);
				for (int k = 0; k < 8; k++) {
					context.waitTick();
					System.out.println("[pktest] probe tick " + k + ": " + context.computeOnClient(mc -> String.format("sprinting=%s speed=%.3f food=%d sprintKey=%s fwd=%s",
							mc.player.isSprinting(), mc.player.getDeltaMovement().horizontalDistance(), mc.player.getFoodData().getFoodLevel(),
							mc.options.keySprint.isDown(), mc.options.keyUp.isDown())));
				}
				in.releaseKey(o -> o.keyUp);
				in.releaseKey(o -> o.keySprint);
				server.runCommand("execute as @p run function ptw:restart");
				context.waitTicks(10);
			}
			List<String> failures = new ArrayList<>();
			java.util.Map<String, int[]> tplStats = new java.util.TreeMap<>(); // tpl -> {first try, after retry, failed}
			java.util.Map<String, String> segResult = new java.util.LinkedHashMap<>();
			boolean lab = Boolean.getBoolean("pktest.lab");
			int cpShots = 0;
			long started = System.currentTimeMillis();
			for (int i = 1; i < nodes.size(); i++) {
				Node target = nodes.get(i);
				if (target.kind().startsWith("ladder") || target.kind().startsWith("vine")) continue;
				int attempt = 0;
				boolean ok;
				String detail = "";
				while (true) {
					Node from = prevStand(nodes, i);
					String[] why = new String[1];
					ok = jump(context, from, target, why);
					if (ok) break;
					detail = why[0];
					if (++attempt > 14) break;
					// retry from a few jumps back, so long jumps get their run-up again
					int r = restartPoint(nodes, i, lab);
					BlockPos e0 = nodes.get(r).entry();
					in.releaseKey(o -> o.keyUp);
					in.releaseKey(o -> o.keySprint);
					// start each retry a different fraction of a block back, so take-off lands on a different tick
					double shift = 0.021 * attempt; // 15 tries cover a whole tick of running
					Node nx = nodes.get(Math.min(nodes.size() - 1, r + 1));
					double ddx = nx.entry().getX() - e0.getX(), ddz = nx.entry().getZ() - e0.getZ(), dl = Math.max(1e-6, Math.hypot(ddx, ddz));
					server.runCommand(String.format(java.util.Locale.ROOT, "tp @p %.3f %d %.3f", e0.getX() + 0.5 - ddx / dl * shift, e0.getY() + 1, e0.getZ() + 0.5 - ddz / dl * shift));
					context.waitTicks(10);
					boolean replay = true;
					for (int k = r + 1; k < i && replay; k++) {
						Node t2 = nodes.get(k);
						if (t2.kind().startsWith("ladder") || t2.kind().startsWith("vine")) continue;
						replay = jump(context, prevStand(nodes, k), t2, new String[1]);
					}
					if (!replay) {
						BlockPos fe = from.blocks().get(from.blocks().size() - 1);
						server.runCommand("tp @p " + (fe.getX() + 0.5) + " " + (fe.getY() + 1) + " " + (fe.getZ() + 0.5));
						context.waitTicks(10);
					}
				}
				String key = target.tpl().isEmpty() ? target.kind() : target.tpl();
				int[] st = tplStats.computeIfAbsent(key, k -> new int[3]);
				st[ok ? (attempt == 0 ? 0 : 1) : 2]++;
				if (lab) {
					String seg = null;
					for (int k = i; k >= 0; k--) if (nodes.get(k).seg() != null) { seg = nodes.get(k).seg(); break; }
					// the jump under test is the one right before the next rest platform
					boolean isTest = i + 1 < nodes.size() && nodes.get(i + 1).seg() != null || i + 1 >= nodes.size() - 1;
					if (seg != null && isTest && nodes.get(i).seg() == null)
						segResult.put(seg, ok ? (attempt == 0 ? "ok" : "retry" + attempt) : "FAIL " + detail);
				}
				if (!ok) {
					String msg = "jump " + i + " (" + key + ") to " + rel(origin, target.entry()) + " " + detail;
					failures.add(msg);
					System.out.println("[pktest] FAIL " + msg);
					in.releaseKey(o -> o.keyUp);
					in.releaseKey(o -> o.keySprint);
					BlockPos e = target.entry();
					server.runCommand("tp @p " + (e.getX() + 0.5) + " " + (e.getY() + 1) + " " + (e.getZ() + 0.5));
					context.waitTicks(10);
				} else if (attempt > 0) {
					System.out.println("[pktest] made jump " + i + " (" + key + ") on try " + (attempt + 1));
				}
				if (i % 50 == 0) System.out.println("[pktest] progress " + i + "/" + nodes.size() + " after " + (System.currentTimeMillis() - started) / 1000 + "s, failures " + failures.size());
				if (target.kind().equals("cp")) {
					in.releaseKey(o -> o.keyUp);
					in.releaseKey(o -> o.keySprint);
					context.waitTicks(15);
					int cp = score(server, "ptw_cp");
					System.out.println("[pktest] reached checkpoint, score ptw_cp=" + cp + " floor=" + score(server, "ptw_floor"));
					if (cpShots < 6 || cp % 10 == 0) context.takeScreenshot("cp" + (++cpShots));
				}
			}
			System.out.println("[pktest] jump types (first try / after retry / failed):");
			for (var en : tplStats.entrySet())
				System.out.println("[pktest]   " + en.getKey() + ": " + en.getValue()[0] + " / " + en.getValue()[1] + " / " + en.getValue()[2]);
			if (lab) {
				for (var en : segResult.entrySet()) System.out.println("[pktest] LAB " + en.getKey() + " " + en.getValue());
				System.out.println("[pktest] lab done, " + failures.size() + " failed jumps");
				return;
			}
			in.releaseKey(o -> o.keyUp);
			in.releaseKey(o -> o.keySprint);
			context.waitTicks(20);
			System.out.println("[pktest] bot finished with " + failures.size() + " failed jumps of " + (nodes.size() - 1));
			int run = score(server, "ptw_run"), time = score(server, "ptw_time"), best = score(server, "ptw_best"), board = score(server, "ptw_board");
			System.out.println("[pktest] run=" + run + " time=" + time + " best=" + best + " board=" + board + " falls=" + score(server, "ptw_falls"));
			check(run == 0 && time > 0 && best == time && board == -time, "finish stopped the timer and set the best time");
			check(context.computeOnClient(mc -> mc.player.getInventory().contains(s -> s.getHoverName().getString().equals("Parkour Champion"))), "got the trophy");
			context.takeScreenshot("finish");

			// Fall: step off the finish pad edge downward -> back to the last checkpoint
			int cpBefore = score(server, "ptw_cp");
			int floorY = score(server, "ptw_floor");
			System.out.println("[pktest] fall line here: y=" + floorY);
			server.runCommand("execute as @p at @p run tp @p ~ " + (floorY - 2) + " ~");
			context.waitTicks(10);
			boolean back = server.computeOnServer(s -> {
				var p = s.getPlayerList().getPlayers().get(0);
				return s.overworld().getEntities(EntityTypeTest.forClass(Marker.class), m -> m.entityTags().contains("ptw_cp") && m.position().distanceTo(p.position()) < 1.0).size() == 1;
			});
			check(back, "falling sends you back to your checkpoint (" + cpBefore + ")");

			// Restart item: select slot 9 and use it
			in.pressKey(o -> o.keyHotbarSlots[8]);
			context.waitTicks(5);
			System.out.println("[pktest] holding " + context.computeOnClient(mc -> mc.player.getMainHandItem().getHoverName().getString())
					+ " (server: " + server.computeOnServer(s2 -> s2.getPlayerList().getPlayers().get(0).getMainHandItem().getHoverName().getString()) + ")");
			in.pressKey(o -> o.keyUse);
			context.waitTicks(10);
			System.out.println("[pktest] use stat: " + server.computeOnServer(s2 -> s2.getPlayerList().getPlayers().get(0).getStats()
					.getValue(net.minecraft.stats.Stats.ITEM_USED.get(net.minecraft.world.item.Items.CARROT_ON_A_STICK))));
			System.out.println("[pktest] after use: ptw_use=" + score(server, "ptw_use") + " cp=" + score(server, "ptw_cp") + " time=" + score(server, "ptw_time"));
			check(score(server, "ptw_cp") == 0 && score(server, "ptw_time") == 0, "Restart item takes you back to the start");
			context.takeScreenshot("leaderboard");
			check(failures.isEmpty(), "every jump made by the bot: " + failures);
		}
	}

	/** Builds the ready-made world: course at the spawn, adventure mode, friendly settings. */
	static void makeWorld(ClientGameTestContext context) {
		TestWorldSave save;
		try (TestSingleplayerContext sp = context.worldBuilder().adjustSettings(s -> s.setName("Parkour Through the Worlds")).create()) {
			waitForChunks(sp);
			save = sp.getWorldSave();
		}
		try {
			Path dps = save.getSaveDirectory().resolve("datapacks");
			Files.createDirectories(dps);
			Files.copy(Path.of(System.getProperty("pktest.zip")), dps.resolve("parkour-through-the-worlds-datapack.zip"));
		} catch (Exception e) {
			throw new RuntimeException(e);
		}
		try (TestSingleplayerContext sp = save.open()) {
			waitForChunks(sp);
			TestServerContext server = sp.getServer();
			for (String c : new String[] {"gamerule fall_damage false", "gamerule keep_inventory true", "gamerule spawn_mobs false",
					"gamerule spawn_monsters false", "gamerule spawn_phantoms false", "gamerule spawn_patrols false",
					"gamerule spawn_wandering_traders false", "gamerule advance_time false", "gamerule advance_weather false",
					"time set day", "weather clear", "difficulty peaceful", "defaultgamemode adventure", "gamemode adventure @a"}) {
				server.runCommand(c);
			}
			server.runCommand("execute as @p at @p run function ptw:build");
			context.waitFor(mc -> mc.player.getY() > 150, 6000);
			context.waitTicks(60);
			server.runCommand("execute as @p at @p run setworldspawn ~ ~ ~ -90");
			waitForChunks(sp);
			context.takeScreenshot("world-spawn");
			System.out.println("[pktest] world built at " + context.computeOnClient(mc -> mc.player.blockPosition()));
		}
		try {
			Path out = Path.of(System.getProperty("pktest.makeworld"));
			Files.createDirectories(out.getParent());
			try (var zip = new java.util.zip.ZipOutputStream(Files.newOutputStream(out)); var walk = Files.walk(save.getSaveDirectory())) {
				for (Path f : (Iterable<Path>) walk::iterator) {
					if (Files.isDirectory(f) || f.getFileName().toString().equals("session.lock")) continue;
					String name = "Parkour Through the Worlds/" + save.getSaveDirectory().relativize(f).toString().replace('\\', '/');
					zip.putNextEntry(new java.util.zip.ZipEntry(name));
					Files.copy(f, zip);
					zip.closeEntry();
				}
			}
			System.out.println("[pktest] wrote " + out);
		} catch (Exception e) {
			throw new RuntimeException(e);
		}
	}

	/** Opens the released world zip like a player would and checks it starts at the course. */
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
			try (var zin = new java.util.zip.ZipInputStream(Files.newInputStream(Path.of(System.getProperty("pktest.verifyworld"))))) {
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
			check(context.computeOnClient(mc -> mc.player.getY() > 199), "you start up at the course (y=" + context.computeOnClient(mc -> mc.player.getY()) + ")");
			check(context.computeOnClient(mc -> mc.gameMode.getPlayerMode().getName()).equals("adventure"), "adventure mode");
			check(context.computeOnClient(mc -> mc.player.getInventory().getItem(8).getHoverName().getString()).equals("Restart course"), "items in the hotbar");
			check(server.computeOnServer(s -> s.getCommandStorage().get(net.minecraft.resources.Identifier.fromNamespaceAndPath("ptw", "state")).contains("built")), "course is built and the datapack is active");
			// walk off the start: the timer starts
			context.getInput().holdKeyFor(o -> o.keyUp, 40);
			context.waitTicks(20);
			System.out.println("[pktest] after walking off: run=" + score(server, "ptw_run") + " time=" + score(server, "ptw_time") + " falls=" + score(server, "ptw_falls") + " cp=" + score(server, "ptw_cp"));
			context.takeScreenshot("verify-world");
		}
	}

	/** The block you jump from to reach node i (a ladder's base is climbed, not stood on). */
	static Node prevStand(List<Node> nodes, int i) {
		Node from = nodes.get(i - 1);
		if (from.kind().startsWith("ladder") || from.kind().startsWith("vine")) from = nodes.get(i - 2);
		return from;
	}

	/** Where to retry from: the last wide landing (platform, runway, checkpoint) within a few jumps. */
	static int restartPoint(List<Node> nodes, int i, boolean lab) {
		for (int k = i - 1; k >= Math.max(0, i - 4); k--) {
			Node n = nodes.get(k);
			if (lab && n.seg() != null) return k;
			if (!lab && (n.kind().equals("plat") || n.kind().equals("cp") || n.kind().equals("lobby") || n.kind().equals("run") || n.kind().equals("ice"))) return k;
		}
		int k = Math.max(0, i - 3);
		while (k > 0 && (nodes.get(k).kind().startsWith("ladder") || nodes.get(k).kind().startsWith("vine") || nodes.get(k).kind().equals("top"))) k--;
		return k;
	}

	/**
	 * Vanilla movement, along one line: how far (horizontally) a jump goes before the feet come back down to
	 * `surf` (relative to the feet now). `ground` = jump from the ground this tick; `v` = speed along the line;
	 * `mode` = 1 hold forward, 0 no keys, -1 hold back during the flight; `cap` = head room (or 9).
	 */
	static double flight(boolean ground, double v, double y, double vy, boolean sprint, int mode, double surf, double groundSlip, double cap) {
		double x = 0;
		if (ground) {
			double u = v + (sprint ? 0.13 : 0.1) * 0.216 / (groundSlip * groundSlip * groundSlip) + (sprint ? 0.2 : 0);
			x = u;
			v = u * groundSlip * 0.91;
			y = Math.min(0.42, cap);
			vy = y >= cap ? 0 : (0.42 - 0.08) * 0.98;
		}
		double a = mode == 1 ? (sprint ? 0.026 : 0.02) : mode == -1 ? -0.02 : 0;
		for (int t = 0; t < 80; t++) {
			if (vy < 0 && y <= surf) return x;
			double u = v + a;
			x += u;
			v = u * 0.91;
			double ny = y + vy;
			if (ny > cap) { ny = cap; vy = 0; }
			y = ny;
			vy = (vy - 0.08) * 0.98;
		}
		return x;
	}

	/** One jump with movement keys only. On the ground: run (or walk) at the target and take off when the
	 *  predicted flight lands on it, or on the last tick the feet are still on the block. In the air: each tick,
	 *  hold forward, nothing or back, whichever lands closest to the target's centre. Round a wall: aim through
	 *  `via` first. */
	static boolean jump(ClientGameTestContext context, Node from, Node target, String[] why) {
		var in = context.getInput();
		Set<BlockPos> goal = new HashSet<>(target.blocks());
		BlockPos fb = from.blocks().get(from.blocks().size() - 1);
		Vec3 end = Vec3.atBottomCenterOf(target.entry()).add(0, 1, 0);
		Vec3 start = Vec3.atBottomCenterOf(fb).add(0, 1, 0);
		double[] takeoff = null;
		boolean jumped = false;
		String lastMode = "";
		for (int t = 0; t < 200; t++) {
			// act: 0 = forward (walk), 4 = forward + sprint, 1 = jump (sprinting), 5 = jump (walking), 2 = back, 3 = no keys
			int act = context.computeOnClient(mc -> {
				var p = mc.player;
				Vec3 aim = end;
				boolean viaPhase = false;
				if (target.via() != null) {
					Vec3 dir = end.subtract(start);
					double along = p.position().subtract(start).dot(dir) / dir.lengthSqr();
					double viaAlong = target.via().subtract(start).dot(dir) / dir.lengthSqr();
					if (along < viaAlong) { aim = target.via(); viaPhase = true; }
				}
				double dx = aim.x - p.getX(), dz = aim.z - p.getZ();
				float yaw = (float) (Math.toDegrees(Math.atan2(dz, dx)) - 90.0);
				p.setYRot(yaw); p.yRotO = yaw; p.setXRot(0); p.xRotO = 0;
				double ex = end.x - p.getX(), ez = end.z - p.getZ();
				double D = Math.hypot(ex, ez);
				Vec3 v = p.getDeltaMovement();
				double vAlong = D < 1e-6 ? 0 : (v.x * ex + v.z * ez) / D;
				// the top of what we land on: fences and walls stand 1.5 high
				BlockPos tb = target.entry();
				double top = tb.getY() + mc.level.getBlockState(tb).getCollisionShape(mc.level, tb).max(net.minecraft.core.Direction.Axis.Y);
				double surf = top - p.getY();
				// head room right above (a head-hitter's ceiling)
				double cap = 9;
				for (int k = 2; k <= 3; k++) {
					BlockPos c = BlockPos.containing(p.getX(), p.getY() + 1.8 + k - 2 + 0.1, p.getZ());
					if (!mc.level.getBlockState(c).getCollisionShape(mc.level, c).isEmpty()) { cap = c.getY() - (p.getY() + 1.8); break; }
				}
				boolean sprinting = p.isSprinting();
				if (!p.onGround()) {
					if (viaPhase) return 4;
					double best = 1e9; int pick = 4;
					for (int mode : new int[] {1, 0, -1}) {
						double L = flight(false, vAlong, 0, v.y, sprinting, mode, surf, 0.6, cap);
						double err = Math.abs(L - D);
						if (err < best - 1e-9) { best = err; pick = mode == 1 ? 4 : mode == 0 ? 3 : 2; }
					}
					return pick;
				}
				BlockPos below = BlockPos.containing(p.getX(), p.getY() - 0.5, p.getZ());
				double slip = mc.level.getBlockState(below).getBlock().getFriction();
				// would the feet still be on a block next tick, running on?
				double runStep = (sprinting ? 0.13 : 0.1) * 0.216 / (slip * slip * slip);
				double fx = Math.cos(Math.toRadians(yaw + 90)), fz = Math.sin(Math.toRadians(yaw + 90));
				double nx = p.getX() + v.x + fx * runStep, nz = p.getZ() + v.z + fz * runStep, y = p.getY() - 0.05;
				boolean supported = false;
				for (double ox : new double[] {-0.29, 0.29})
					for (double oz : new double[] {-0.29, 0.29}) {
						BlockPos under = BlockPos.containing(nx + ox, y, nz + oz);
						if (!mc.level.getBlockState(under).getCollisionShape(mc.level, under).isEmpty()) supported = true;
					}
				// walk or sprint: walk when a walking jump at full walking speed reaches the target easily
				double walkMax = flight(true, 0.1 * 0.216 / 0.216 * 0.546 / (1 - 0.546), 0, 0, false, 1, surf, 0.6, cap);
				boolean wantSprint = viaPhase || D > walkMax - 0.4 || (surf > 0.4 && D > 1.2);
				boolean onTarget = goal.contains(below);
				if (onTarget) return 3;
				if (!supported) return wantSprint ? 1 : 5; // the edge: jump now
				if (viaPhase) return 4;					// round a wall: run on to the edge
				double Lf = flight(true, vAlong, 0, 0, wantSprint, 1, surf, slip, cap);
				double Lb = flight(true, vAlong, 0, 0, wantSprint, -1, surf, slip, cap);
				if (D <= Lf - 0.6 && D >= Lb) return wantSprint ? 1 : 5; // this jump lands on it easily (near the limit: wait for the edge)
				if (D < Lb && vAlong > 0.05) return 2;					 // too fast for it: brake
				return wantSprint ? 4 : 0;
			});
			lastMode += act;
			if (act == 1 || act == 5) {
				takeoff = context.computeOnClient(mc -> new double[] {mc.player.getX(), mc.player.getY(), mc.player.getZ(), mc.player.getDeltaMovement().horizontalDistance()});
				jumped = true;
				in.releaseKey(o -> o.keyDown);
				in.holdKey(o -> o.keyUp);
				if (act == 1) in.holdKey(o -> o.keySprint); else in.releaseKey(o -> o.keySprint);
				in.holdKey(o -> o.keyJump);
				context.waitTick();
				in.releaseKey(o -> o.keyJump);
			} else if (act == 2) {
				in.releaseKey(o -> o.keyUp);
				in.releaseKey(o -> o.keySprint);
				in.holdKey(o -> o.keyDown);
				context.waitTick();
			} else if (act == 3) {
				in.releaseKey(o -> o.keyUp);
				in.releaseKey(o -> o.keyDown);
				context.waitTick();
			} else {
				in.releaseKey(o -> o.keyDown);
				in.holdKey(o -> o.keyUp);
				if (act == 4) in.holdKey(o -> o.keySprint); else in.releaseKey(o -> o.keySprint);
				context.waitTick();
			}
			boolean landed = context.computeOnClient(mc -> {
				var p = mc.player;
				if (!p.onGround()) return false;
				for (BlockPos b : goal) {
					if (Math.abs(p.getX() - (b.getX() + 0.5)) < 0.85 && Math.abs(p.getZ() - (b.getZ() + 0.5)) < 0.85
							&& p.getY() >= b.getY() + 0.8 && p.getY() <= b.getY() + 1.6) return true;
				}
				return false;
			});
			if (landed) {
				in.releaseKey(o -> o.keyDown);
				return true;
			}
			// fell well below the take-off height: this try is over
			if (jumped && context.computeOnClient(mc -> mc.player.getY()) < start.y - 4) break;
		}
		in.releaseKey(o -> o.keyDown);
		double[] tk = takeoff;
		why[0] = "takeoff=" + (tk == null ? "-" : String.format("(%.2f,%.2f,%.2f) speed %.3f from block (%d,%d,%d)", tk[0], tk[1], tk[2], tk[3], fb.getX(), fb.getY(), fb.getZ()))
				+ " keys=" + (lastMode.length() > 60 ? lastMode.substring(lastMode.length() - 60) : lastMode);
		return false;
	}

	static BlockPos pos(BlockPos origin, JsonArray a) {
		return origin.offset(a.get(0).getAsInt(), a.get(1).getAsInt(), a.get(2).getAsInt());
	}

	static String rel(BlockPos origin, BlockPos b) {
		return "[" + (b.getX() - origin.getX()) + "," + (b.getY() - origin.getY()) + "," + (b.getZ() - origin.getZ()) + "]";
	}

	static int score(TestServerContext server, String obj) {
		return server.computeOnServer(s -> s.getScoreboard().getOrCreatePlayerScore(s.getPlayerList().getPlayers().get(0),
				s.getScoreboard().getObjective(obj)).get());
	}

	static void check(boolean ok, String what) {
		if (!ok) throw new AssertionError("FAILED: " + what);
		System.out.println("[pktest] PASS: " + what);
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
