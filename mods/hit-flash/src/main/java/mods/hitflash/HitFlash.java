package mods.hitflash;

import java.io.IOException;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.List;

import com.mojang.blaze3d.platform.InputConstants;

import net.fabricmc.api.ClientModInitializer;
import net.fabricmc.fabric.api.client.event.lifecycle.v1.ClientTickEvents;
import net.fabricmc.fabric.api.client.keymapping.v1.KeyMappingHelper;
import net.fabricmc.loader.api.FabricLoader;
import net.minecraft.client.KeyMapping;
import net.minecraft.client.Minecraft;
import net.minecraft.network.chat.Component;
import net.minecraft.resources.Identifier;

/** Everything you hit flashes dark red, for as long as you choose. */
public class HitFlash implements ClientModInitializer {
	/** Dark red blended over the body and armour; the first byte is how much of the normal colours stays (40%). */
	public static final int BODY_COLOR = 0x66780000;
	/** Takes most of the blue and green out of armour before the red goes over it. */
	public static final int ARMOR_TINT = 0xFFFF5050;
	/** Row of the game's overlay texture for our dark red. The game itself only uses rows 3 and 10. */
	public static final int OVERLAY_ROW = 0;

	/** The choices, in ticks (20 per second): 0.1, 0.2, 0.3 and 0.5 seconds. */
	public static final List<Integer> CHOICES = List.of(2, 4, 6, 10);
	private static final int DEFAULT = 6;

	/** True while something that's flashing is being drawn (render thread only). */
	public static boolean drawingFlash;

	public static KeyMapping lengthKey;
	private static int ticks = DEFAULT;

	@Override
	public void onInitializeClient() {
		ticks = load();
		KeyMapping.Category category = KeyMapping.Category.register(Identifier.fromNamespaceAndPath("hitflash", "main"));
		lengthKey = KeyMappingHelper.registerKeyMapping(new KeyMapping("key.hitflash.length", InputConstants.KEY_H, category));
		ClientTickEvents.END_CLIENT_TICK.register(HitFlash::tick);
	}

	public static int ticks() {
		return ticks;
	}

	private static void tick(Minecraft client) {
		while (client.player != null && lengthKey.consumeClick()) {
			ticks = CHOICES.get((CHOICES.indexOf(ticks) + 1) % CHOICES.size());
			save();
			client.player.sendOverlayMessage(Component.translatable("message.hitflash.length", seconds()));
		}
	}

	private static String seconds() {
		return String.valueOf(ticks / 20.0);
	}

	private static Path file() {
		return FabricLoader.getInstance().getConfigDir().resolve("hitflash.txt");
	}

	private static int load() {
		try {
			int saved = (int) Math.round(Double.parseDouble(Files.readString(file()).trim()) * 20);
			return CHOICES.contains(saved) ? saved : DEFAULT;
		} catch (IOException | NumberFormatException e) {
			return DEFAULT; // first start, or a file someone edited by hand
		}
	}

	private static void save() {
		try {
			Files.writeString(file(), seconds() + "\n");
		} catch (IOException e) {
			// The choice still works until the game closes.
		}
	}
}
