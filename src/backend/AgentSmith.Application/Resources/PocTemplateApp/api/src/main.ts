import "reflect-metadata";
import { NestFactory } from "@nestjs/core";
import { AppModule } from "./app.module";

// One process serves everything on one port: the api under /api, /healthz, and the built web for every other path.
async function bootstrap() {
  const app = await NestFactory.create(AppModule.register(process.env));
  app.setGlobalPrefix("api", { exclude: ["healthz"] });
  app.enableShutdownHooks();
  await app.listen(Number(process.env.PORT ?? 8080), "0.0.0.0");
}

void bootstrap();
