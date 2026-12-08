import { Controller, Get, Req } from "@nestjs/common";
import type { Request } from "express";
import { currentUser } from "./current-user";

/** GET /api/me: who is signed in, { user: null } when nobody is. */
@Controller("me")
export class MeController {
  @Get()
  me(@Req() request: Request) {
    return { user: currentUser(request.headers, process.env) };
  }
}
