package mods.pearlhighlighter.mixin;

import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;

import com.llamalad7.mixinextras.injector.wrapoperation.Operation;
import com.llamalad7.mixinextras.injector.wrapoperation.WrapOperation;
import com.mojang.blaze3d.vertex.PoseStack;

import mods.pearlhighlighter.PearlHighlighter;
import net.minecraft.client.renderer.SubmitNodeCollector;
import net.minecraft.client.renderer.entity.ThrownItemRenderer;
import net.minecraft.client.renderer.entity.state.ThrownItemRenderState;
import net.minecraft.client.renderer.item.ItemStackRenderState;
import net.minecraft.client.renderer.state.level.CameraRenderState;
import net.minecraft.world.entity.Entity;

@Mixin(ThrownItemRenderer.class)
public abstract class ThrownItemRendererMixin {
	@Inject(method = "extractRenderState(Lnet/minecraft/world/entity/Entity;Lnet/minecraft/client/renderer/entity/state/ThrownItemRenderState;F)V", at = @At("TAIL"))
	private void pearlhighlighter$mark(Entity entity, ThrownItemRenderState state, float partialTicks, CallbackInfo ci) {
		((PearlHighlighter.Marked) state).pearlhighlighter$setRed(PearlHighlighter.isOpponentPearl(entity));
	}

	@WrapOperation(method = "submit(Lnet/minecraft/client/renderer/entity/state/ThrownItemRenderState;Lcom/mojang/blaze3d/vertex/PoseStack;Lnet/minecraft/client/renderer/SubmitNodeCollector;Lnet/minecraft/client/renderer/state/level/CameraRenderState;)V",
			at = @At(value = "INVOKE", target = "Lnet/minecraft/client/renderer/item/ItemStackRenderState;submit(Lcom/mojang/blaze3d/vertex/PoseStack;Lnet/minecraft/client/renderer/SubmitNodeCollector;III)V"))
	private void pearlhighlighter$draw(ItemStackRenderState item, PoseStack pose, SubmitNodeCollector collector, int light, int overlay, int outline,
			Operation<Void> normal, ThrownItemRenderState state, PoseStack samePose, SubmitNodeCollector sameCollector, CameraRenderState camera) {
		if (((PearlHighlighter.Marked) state).pearlhighlighter$isRed()) {
			PearlHighlighter.draw(pose, collector, state.distanceToCameraSq);
		} else {
			normal.call(item, pose, collector, light, overlay, outline);
		}
	}
}
