package mods.durabilityviewer.test;

import mods.durabilityviewer.Durability;
import mods.durabilityviewer.DurabilityViewer;
import net.fabricmc.fabric.api.client.gametest.v1.context.ClientGameTestContext;
import net.fabricmc.fabric.api.client.gametest.v1.context.TestServerContext;
import net.minecraft.client.gui.screens.inventory.InventoryScreen;
import net.minecraft.world.item.ItemStack;
import net.minecraft.world.item.Items;

/** In-game checks: the percentage maths, labels drawn on the hotbar and in the inventory, and worn armour by the hotbar. */
@SuppressWarnings("UnstableApiUsage")
final class DurabilityViewerChecks {
	private DurabilityViewerChecks() {}

	/** `toggleHud`: what F1 does (hide or show the HUD); it changed between game versions. */
	static void run(ClientGameTestContext context, TestServerContext server, java.util.function.Consumer<net.minecraft.client.Minecraft> toggleHud) {
		// 1. The maths.
		ItemStack sword = new ItemStack(Items.DIAMOND_SWORD); // 1561 uses
		assertTrue(Durability.label(sword, false) == null, "a new sword gets no label");
		assertTrue("100%".equals(Durability.label(sword, true)), "a new sword reads 100% where asked");
		sword.setDamageValue(1);
		assertTrue("99%".equals(Durability.label(sword, false)), "one use down reads 99%, not 100%");
		sword.setDamageValue(780);
		assertTrue("50%".equals(Durability.label(sword, false)), "half used reads 50% (got " + Durability.label(sword, false) + ")");
		sword.setDamageValue(1560);
		assertTrue("1%".equals(Durability.label(sword, false)), "one use left reads 1%, not 0%");
		assertTrue(Durability.label(new ItemStack(Items.STONE), true) == null, "blocks get no label");

		// 2. In game.
		server.runCommand("gamerule spawn_monsters false");
		server.runCommand("time set day");
		server.runCommand("gamerule advance_time false");
		server.runCommand("gamemode survival @a");
		server.runCommand("clear @a");
		server.runCommand("item replace entity @a hotbar.0 with diamond_sword[damage=1400]");
		server.runCommand("item replace entity @a hotbar.1 with iron_pickaxe[damage=100]");
		server.runCommand("item replace entity @a hotbar.2 with bow[damage=200]");
		server.runCommand("item replace entity @a hotbar.3 with netherite_axe");
		server.runCommand("item replace entity @a hotbar.4 with cobblestone 32");
		server.runCommand("item replace entity @a weapon.offhand with shield[damage=300]");
		server.runCommand("item replace entity @a inventory.0 with diamond_shovel[damage=1000]");
		server.runCommand("item replace entity @a inventory.1 with fishing_rod[damage=60]");
		server.runCommand("item replace entity @a armor.head with diamond_helmet");
		server.runCommand("item replace entity @a armor.chest with diamond_chestplate[damage=400]");
		server.runCommand("item replace entity @a armor.legs with iron_leggings[damage=200]");
		server.runCommand("item replace entity @a armor.feet with golden_boots[damage=80]");
		context.waitTicks(20);

		int before = context.computeOnClient(mc -> Durability.drawn);
		context.waitTicks(5);
		// per frame: sword, pickaxe, bow and shield on the hotbar, plus the 4 worn armour pieces (helmet at 100%)
		assertTrue(context.computeOnClient(mc -> Durability.drawn) > before, "labels drawn on the hotbar");
		assertTrue(context.computeOnClient(mc -> DurabilityViewer.armorShown) == 4, "all 4 worn armour pieces shown by the hotbar");
		context.takeScreenshot("hotbar");

		context.setScreen(() -> new InventoryScreen(net.minecraft.client.Minecraft.getInstance().player));
		context.waitTicks(10);
		before = context.computeOnClient(mc -> Durability.drawn);
		context.waitTicks(5);
		assertTrue(context.computeOnClient(mc -> Durability.drawn) > before, "labels drawn in the inventory");
		context.takeScreenshot("inventory");
		context.setScreen(() -> null);
		context.waitTicks(5);

		// F1 hides the HUD: the worn armour row goes with it, and comes back with it
		context.runOnClient(toggleHud::accept);
		context.waitTicks(5);
		int frames = context.computeOnClient(mc -> DurabilityViewer.armorFrames);
		context.waitTicks(10);
		assertTrue(context.computeOnClient(mc -> DurabilityViewer.armorFrames) == frames, "F1 (hide HUD) hides the worn armour too");
		context.runOnClient(toggleHud::accept);
		context.waitTicks(10);
		assertTrue(context.computeOnClient(mc -> DurabilityViewer.armorFrames) > frames
				&& context.computeOnClient(mc -> DurabilityViewer.armorShown) == 4, "F1 again shows it again");

		server.runCommand("clear @a");
		context.waitTicks(5);
		assertTrue(context.computeOnClient(mc -> DurabilityViewer.armorShown) == 0, "no armour worn: nothing shown by the hotbar");
		System.out.println("[durabilityviewer] all checks passed");
	}

	private static void assertTrue(boolean ok, String what) {
		if (!ok) throw new AssertionError("FAILED: " + what);
		System.out.println("[durabilityviewer] PASS: " + what);
	}
}
