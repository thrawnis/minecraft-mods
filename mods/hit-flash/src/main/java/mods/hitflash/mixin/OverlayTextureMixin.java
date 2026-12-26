package mods.hitflash.mixin;

import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.ModifyArg;

import mods.hitflash.HitFlash;
import net.minecraft.client.renderer.texture.OverlayTexture;

@Mixin(OverlayTexture.class)
public abstract class OverlayTextureMixin {
	// The game paints rows 0-7 of this small texture red but only uses row 3: make an unused row dark red.
	@ModifyArg(method = "<init>", at = @At(value = "INVOKE", target = "Lcom/mojang/blaze3d/platform/NativeImage;setPixel(III)V", ordinal = 0), index = 2)
	private int hitflash$darkRedRow(int x, int y, int color) {
		return y == HitFlash.OVERLAY_ROW ? HitFlash.BODY_COLOR : color;
	}
}
