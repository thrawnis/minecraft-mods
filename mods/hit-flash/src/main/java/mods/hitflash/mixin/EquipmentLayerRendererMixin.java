package mods.hitflash.mixin;

import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.At;

import com.llamalad7.mixinextras.injector.ModifyExpressionValue;
import com.llamalad7.mixinextras.injector.ModifyReturnValue;
import com.llamalad7.mixinextras.injector.wrapoperation.Operation;
import com.llamalad7.mixinextras.injector.wrapoperation.WrapOperation;

import mods.hitflash.HitFlash;
import net.minecraft.client.renderer.entity.layers.EquipmentLayerRenderer;
import net.minecraft.client.renderer.rendertype.RenderType;
import net.minecraft.client.renderer.rendertype.RenderTypes;
import net.minecraft.client.renderer.texture.OverlayTexture;
import net.minecraft.resources.Identifier;
import net.minecraft.util.ARGB;

/**
 * Armour has no hit flash of its own, so someone in full armour would hardly show one. While they flash, their
 * armour is drawn the way bodies are, which does take the red.
 */
@Mixin(EquipmentLayerRenderer.class)
public abstract class EquipmentLayerRendererMixin {
	@ModifyExpressionValue(method = "renderLayers*", at = @At(value = "FIELD", target = "Lnet/minecraft/client/renderer/texture/OverlayTexture;NO_OVERLAY:I"))
	private int hitflash$darkRed(int none) {
		return HitFlash.drawingFlash ? OverlayTexture.pack(0, HitFlash.OVERLAY_ROW) : none;
	}

	@WrapOperation(method = "renderLayers*", at = @At(value = "INVOKE",
			target = "Lnet/minecraft/client/renderer/rendertype/RenderTypes;armorCutoutNoCull(Lnet/minecraft/resources/Identifier;)Lnet/minecraft/client/renderer/rendertype/RenderType;"))
	private RenderType hitflash$likeBody(Identifier texture, Operation<RenderType> armor) {
		return HitFlash.drawingFlash ? RenderTypes.entityCutoutZOffset(texture) : armor.call(texture);
	}

	// Enchanted armour, which 26.3 and newer draw in one go with its shine (older versions add the shine afterwards).
	@WrapOperation(method = "renderLayers*", require = 0, at = @At(value = "INVOKE",
			target = "Lnet/minecraft/client/renderer/rendertype/RenderTypes;armorCutoutNoCullGlint(Lnet/minecraft/resources/Identifier;)Lnet/minecraft/client/renderer/rendertype/RenderType;"))
	private RenderType hitflash$enchantedLikeBody(Identifier texture, Operation<RenderType> armor) {
		return HitFlash.drawingFlash ? RenderTypes.entityCutoutZOffset(texture) : armor.call(texture);
	}

	// Without this, the red over teal diamond armour comes out grey.
	@ModifyReturnValue(method = "getColorForLayer", at = @At("RETURN"))
	private static int hitflash$lessBlueAndGreen(int color) {
		return HitFlash.drawingFlash && color != 0 ? ARGB.multiply(color, HitFlash.ARMOR_TINT) : color; // 0 = layer not shown
	}
}
