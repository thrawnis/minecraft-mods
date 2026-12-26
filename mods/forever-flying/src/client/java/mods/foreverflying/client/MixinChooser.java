package mods.foreverflying.client;

import java.util.List;
import java.util.Set;

import org.objectweb.asm.tree.ClassNode;
import org.spongepowered.asm.mixin.extensibility.IMixinConfigPlugin;
import org.spongepowered.asm.mixin.extensibility.IMixinInfo;

import net.fabricmc.loader.api.FabricLoader;
import net.fabricmc.loader.api.SemanticVersion;
import net.fabricmc.loader.api.Version;
import net.fabricmc.loader.api.VersionParsingException;

/** Minecraft 26.2 moved the "am I inside a block?" check from LevelRenderer to Camera: use the mixin that fits. */
public class MixinChooser implements IMixinConfigPlugin {
	private static final boolean AT_LEAST_26_2 = atLeast("26.2-");

	private static boolean atLeast(String version) {
		try {
			Version game = FabricLoader.getInstance().getModContainer("minecraft").orElseThrow().getMetadata().getVersion();
			return game.compareTo((Version) SemanticVersion.parse(version)) >= 0;
		} catch (VersionParsingException e) {
			throw new IllegalStateException(e);
		}
	}

	@Override
	public boolean shouldApplyMixin(String targetClassName, String mixinClassName) {
		if (mixinClassName.endsWith(".CameraMixin")) return AT_LEAST_26_2;
		if (mixinClassName.endsWith(".LevelRendererMixin")) return !AT_LEAST_26_2;
		return true;
	}

	@Override
	public void onLoad(String mixinPackage) {
	}

	@Override
	public String getRefMapperConfig() {
		return null;
	}

	@Override
	public void acceptTargets(Set<String> myTargets, Set<String> otherTargets) {
	}

	@Override
	public List<String> getMixins() {
		return null;
	}

	@Override
	public void preApply(String targetClassName, ClassNode targetClass, String mixinClassName, IMixinInfo mixinInfo) {
	}

	@Override
	public void postApply(String targetClassName, ClassNode targetClass, String mixinClassName, IMixinInfo mixinInfo) {
	}
}
