package mods.durabilityviewer.mixin;

import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;

import mods.durabilityviewer.Durability;
import net.minecraft.client.gui.Font;
import net.minecraft.client.gui.GuiGraphicsExtractor;
import net.minecraft.world.item.ItemStack;

/** Every item slot the game draws (hotbar, inventory, chests, any screen) goes through itemDecorations:
 *  add the durability percentage after the count and the durability bar. */
@Mixin(GuiGraphicsExtractor.class)
public abstract class GuiGraphicsExtractorMixin {
	@Inject(method = "itemDecorations(Lnet/minecraft/client/gui/Font;Lnet/minecraft/world/item/ItemStack;IILjava/lang/String;)V", at = @At("TAIL"))
	private void durabilityviewer$label(Font font, ItemStack stack, int x, int y, String countText, CallbackInfo ci) {
		Durability.draw((GuiGraphicsExtractor) (Object) this, font, stack, x, y, false);
	}
}
