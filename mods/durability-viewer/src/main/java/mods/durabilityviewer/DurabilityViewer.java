package mods.durabilityviewer;

import net.fabricmc.api.ClientModInitializer;
import net.fabricmc.fabric.api.client.rendering.v1.hud.HudElement;
import net.fabricmc.fabric.api.client.rendering.v1.hud.HudElementRegistry;
import net.fabricmc.fabric.api.client.rendering.v1.hud.VanillaHudElements;
import net.minecraft.client.AttackIndicatorStatus;
import net.minecraft.client.DeltaTracker;
import net.minecraft.client.Minecraft;
import net.minecraft.client.gui.GuiGraphicsExtractor;
import net.minecraft.resources.Identifier;
import net.minecraft.world.entity.EquipmentSlot;
import net.minecraft.world.entity.HumanoidArm;
import net.minecraft.world.item.ItemStack;

/** Durability percentages on item slots (see the mixin), plus the armour you're wearing shown next to the hotbar. */
public class DurabilityViewer implements ClientModInitializer {
	public static final String MOD_ID = "durabilityviewer";
	static final EquipmentSlot[] ARMOR = {EquipmentSlot.HEAD, EquipmentSlot.CHEST, EquipmentSlot.LEGS, EquipmentSlot.FEET};
	/** How many armour pieces were drawn next to the hotbar last frame (for the in-game tests). */
	public static int armorShown;
	/** How many frames the worn-armour row has been drawn in (for the in-game tests). */
	public static int armorFrames;

	@Override
	public void onInitializeClient() {
		HudElementRegistry.attachElementAfter(VanillaHudElements.HOTBAR, Identifier.fromNamespaceAndPath(MOD_ID, "worn_armor"),
				new WornArmor());
	}

	/** The game stopped passing the time between frames in 26.4, so this answers to both forms of the call. */
	static final class WornArmor implements HudElement {
		@Override
		public void extractRenderState(GuiGraphicsExtractor g, DeltaTracker delta) { // up to 26.3
			wornArmor(g);
		}

		public void extractRenderState(GuiGraphicsExtractor g) { // 26.4 and newer
			wornArmor(g);
		}
	}

	/** The worn armour (anything in an armour slot that wears out, including an elytra) in a row to the right of the
	 *  hotbar, each with its durability percentage. */
	static void wornArmor(GuiGraphicsExtractor g) {
		Minecraft mc = Minecraft.getInstance();
		armorShown = 0;
		armorFrames++;
		if (mc.player == null || mc.player.isSpectator()) return; // hidden with F1: the game skips the whole hotbar group
		int x = g.guiWidth() / 2 + 91 + 6;
		// make room for what vanilla puts there: the off-hand slot (left-handed players) and the attack indicator
		if (mc.options.mainHand().get() == HumanoidArm.LEFT && !mc.player.getOffhandItem().isEmpty()) x += 29;
		if (mc.options.attackIndicator().get() == AttackIndicatorStatus.HOTBAR) x += 24;
		int y = g.guiHeight() - 19;
		for (EquipmentSlot slot : ARMOR) {
			ItemStack stack = mc.player.getItemBySlot(slot);
			if (stack.isEmpty() || !stack.isDamageableItem()) continue;
			g.item(stack, x, y);
			g.itemDecorations(mc.font, stack, x, y);
			if (!stack.isDamaged()) Durability.draw(g, mc.font, stack, x, y, true); // the mixin only labels worn ones
			x += 18;
			armorShown++;
		}
	}
}
