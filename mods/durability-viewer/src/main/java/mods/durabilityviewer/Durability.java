package mods.durabilityviewer;

import net.minecraft.client.gui.Font;
import net.minecraft.client.gui.GuiGraphicsExtractor;
import net.minecraft.world.item.ItemStack;

/** Works out and draws the durability percentage on an item slot. */
public final class Durability {
	/** How many times the label has been drawn (the in-game tests check that it's drawn at all). */
	public static int drawn;

	private Durability() {}

	/** Durability left, as a whole percentage. Never shows 100% for a worn item, or 0% for one that still works. */
	public static int percent(ItemStack stack) {
		int max = stack.getMaxDamage();
		if (max <= 0) return 100;
		int left = max - stack.getDamageValue();
		int p = Math.round(left * 100f / max);
		if (left < max && p >= 100) p = 99;
		if (left > 0 && p <= 0) p = 1;
		return Math.max(0, p);
	}

	/** The label for a slot, or null when it shouldn't have one. `always`: also for items that aren't worn yet. */
	public static String label(ItemStack stack, boolean always) {
		if (stack.isEmpty() || !stack.isDamageableItem()) return null;
		if (!always && !stack.isDamaged()) return null;
		return percent(stack) + "%";
	}

	/** Draws the label at half size in the bottom-right of the 16 x 16 slot at (x, y), just above the durability bar,
	 *  in the bar's colour (green when new, through yellow, to red when nearly broken). */
	public static void draw(GuiGraphicsExtractor g, Font font, ItemStack stack, int x, int y, boolean always) {
		String text = label(stack, always);
		if (text == null) return;
		int color = 0xFF000000 | (stack.isDamaged() ? stack.getBarColor() : 0x55FF55);
		var pose = g.pose();
		pose.pushMatrix();
		pose.translate(x + 17 - font.width(text) * 0.5f, y + 8.5f);
		pose.scale(0.5f, 0.5f);
		g.text(font, text, 0, 0, color, true);
		pose.popMatrix();
		drawn++;
	}
}
