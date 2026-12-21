import { existsSync } from "node:fs";
import { join } from "node:path";
import { type DynamicModule, Module } from "@nestjs/common";
import { ServeStaticModule } from "@nestjs/serve-static";
import { TypeOrmModule } from "@nestjs/typeorm";
import { ConfigController } from "./config.controller";
import { databaseOptions } from "./database";
import { HealthController } from "./health.controller";
import { ItemsModule } from "./items/items.module";
import { MeController } from "./auth/me.controller";
import { DataController } from "./data/data.controller";

const WEB_DIST = join(__dirname, "..", "..", "web", "dist");

@Module({})
export class AppModule {
  /** The app for this environment: the database only when DB_PROVIDER names one, the built web only when it exists. */
  static register(env: NodeJS.ProcessEnv): DynamicModule {
    const database = databaseOptions(env);
    const imports = [
      ...(database ? [TypeOrmModule.forRoot(database), ItemsModule] : []),
      ...(existsSync(WEB_DIST) ? [ServeStaticModule.forRoot({ rootPath: WEB_DIST, exclude: ["/api/{*path}", "/healthz"] })] : []),
    ];
    return { module: AppModule, imports, controllers: [HealthController, ConfigController, MeController, DataController] };
  }
}
