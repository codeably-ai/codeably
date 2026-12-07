import { Controller, Get } from "@nestjs/common";
import { databaseProvider } from "./database";
import { signInMode } from "./auth/current-user";

/** GET /api/config: what the web needs to know about how this app runs (never a secret). */
@Controller("config")
export class ConfigController {
  @Get()
  config() {
    return {
      storage: databaseProvider(process.env) === "none" ? "browser" : "database",
      signIn: signInMode(process.env),
    };
  }
}
