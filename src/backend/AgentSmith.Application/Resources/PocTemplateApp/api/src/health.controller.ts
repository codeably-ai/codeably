import { Controller, Get } from "@nestjs/common";

/** GET /healthz: the platform asks it to know the app is up. Keep it cheap and free of sign-in. */
@Controller("healthz")
export class HealthController {
  @Get()
  health() {
    return { status: "ok" };
  }
}
