package mods.goldenhunger.test;

import net.fabricmc.fabric.api.client.gametest.v1.FabricClientGameTest;
import net.fabricmc.fabric.api.client.gametest.v1.context.ClientGameTestContext;
import net.fabricmc.fabric.api.client.gametest.v1.context.TestDedicatedServerContext;
import net.fabricmc.fabric.api.client.gametest.v1.context.TestSingleplayerContext;

@SuppressWarnings("UnstableApiUsage")
public class GoldenHungerClientGameTest implements FabricClientGameTest {
	@Override
	public void runTest(ClientGameTestContext context) {
		try (TestSingleplayerContext sp = context.worldBuilder().create()) {
			sp.getClientLevel().waitForChunksRender();
			GoldenHungerChecks.run(context, sp.getServer(), "singleplayer", true, mc -> mc.options.hideGui = !mc.options.hideGui);
		}
		try (TestDedicatedServerContext server = context.worldBuilder().createServer(); var connection = server.connect()) {
			connection.getClientLevel().waitForChunksRender();
			GoldenHungerChecks.run(context, server, "server", false, mc -> mc.options.hideGui = !mc.options.hideGui);
		}
	}
}
