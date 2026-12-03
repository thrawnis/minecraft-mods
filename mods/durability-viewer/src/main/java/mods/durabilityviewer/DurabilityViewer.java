package mods.durabilityviewer;

import net.fabricmc.api.ClientModInitializer;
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
				DurabilityViewer::wornArmor);
	}

	/** The worn armour (anything in an armour slot that wears out, including an elytra) in a row to the right of the
	 *  hotbar, each with its durability percentage. */
	static void wornArmor(GuiGraphicsExtractor g, DeltaTracker delta) {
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
