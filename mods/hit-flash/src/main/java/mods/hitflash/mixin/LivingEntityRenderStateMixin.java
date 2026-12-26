package mods.hitflash.mixin;

import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.Unique;

import mods.hitflash.FlashingState;
import net.minecraft.client.renderer.entity.state.LivingEntityRenderState;

@Mixin(LivingEntityRenderState.class)
public abstract class LivingEntityRenderStateMixin implements FlashingState {
	@Unique
	private boolean hitflash$flashing;

	@Override
	public boolean hitflash$isFlashing() {
		return this.hitflash$flashing;
	}

	@Override
	public void hitflash$setFlashing(boolean flashing) {
		this.hitflash$flashing = flashing;
	}
}
