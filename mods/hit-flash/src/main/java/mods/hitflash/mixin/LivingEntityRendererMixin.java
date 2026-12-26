package mods.hitflash.mixin;

import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.Unique;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfoReturnable;

import com.mojang.blaze3d.vertex.PoseStack;

import mods.hitflash.FlashingEntity;
import mods.hitflash.FlashingState;
import mods.hitflash.HitFlash;
import net.minecraft.client.renderer.SubmitNodeCollector;
import net.minecraft.client.renderer.entity.LivingEntityRenderer;
import net.minecraft.client.renderer.entity.state.LivingEntityRenderState;
import net.minecraft.client.renderer.state.level.CameraRenderState;
import net.minecraft.client.renderer.texture.OverlayTexture;
import net.minecraft.world.entity.LivingEntity;

@Mixin(LivingEntityRenderer.class)
public abstract class LivingEntityRendererMixin {
	@Unique
	private static final String SUBMIT = "submit(Lnet/minecraft/client/renderer/entity/state/LivingEntityRenderState;Lcom/mojang/blaze3d/vertex/PoseStack;Lnet/minecraft/client/renderer/SubmitNodeCollector;Lnet/minecraft/client/renderer/state/level/CameraRenderState;)V";

	// For your hits, our flash replaces the game's own half second of bright red. Other damage stays as it is.
	@Inject(method = "extractRenderState(Lnet/minecraft/world/entity/LivingEntity;Lnet/minecraft/client/renderer/entity/state/LivingEntityRenderState;F)V", at = @At("TAIL"))
	private void hitflash$prepare(LivingEntity entity, LivingEntityRenderState state, float partialTicks, CallbackInfo ci) {
		FlashingEntity hit = (FlashingEntity) entity;
		boolean flashing = hit.hitflash$flashing(partialTicks);
		((FlashingState) state).hitflash$setFlashing(flashing);
		if (hit.hitflash$hitByYou()) {
			state.hasRedOverlay = flashing;
		}
	}

	@Inject(method = "getOverlayCoords", at = @At("HEAD"), cancellable = true)
	private static void hitflash$darkRed(LivingEntityRenderState state, float white, CallbackInfoReturnable<Integer> cir) {
		if (((FlashingState) state).hitflash$isFlashing()) {
			cir.setReturnValue(OverlayTexture.pack(OverlayTexture.u(white), HitFlash.OVERLAY_ROW));
		}
	}

	@Inject(method = SUBMIT, at = @At("HEAD"))
	private void hitflash$begin(LivingEntityRenderState state, PoseStack pose, SubmitNodeCollector collector, CameraRenderState camera, CallbackInfo ci) {
		HitFlash.drawingFlash = ((FlashingState) state).hitflash$isFlashing();
	}

	@Inject(method = SUBMIT, at = @At("RETURN"))
	private void hitflash$end(LivingEntityRenderState state, PoseStack pose, SubmitNodeCollector collector, CameraRenderState camera, CallbackInfo ci) {
		HitFlash.drawingFlash = false;
	}
}
