package mods.pearlhighlighter.mixin;

import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.Unique;

import mods.pearlhighlighter.PearlHighlighter;
import net.minecraft.client.renderer.entity.state.ThrownItemRenderState;

@Mixin(ThrownItemRenderState.class)
public abstract class ThrownItemRenderStateMixin implements PearlHighlighter.Marked {
	@Unique
	private boolean pearlhighlighter$red;

	@Override
	public boolean pearlhighlighter$isRed() {
		return this.pearlhighlighter$red;
	}

	@Override
	public void pearlhighlighter$setRed(boolean red) {
		this.pearlhighlighter$red = red;
	}
}
