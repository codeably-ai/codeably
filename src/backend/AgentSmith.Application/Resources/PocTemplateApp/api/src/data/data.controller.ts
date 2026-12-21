import { Body, Controller, Get, Param, Post, Req, Res } from "@nestjs/common";
import type { Request, Response } from "express";
import { type DataAnswer, type DataQuery, dataQuery, dataTables } from "./codeably-data";

/** GET /api/data/:connection/tables and POST /api/data/:connection/query: the web's way to a connection's data, passed
 *  to codeably with the person's viewer token. Its answers (and refusals) come back as codeably gave them. */
@Controller("data")
export class DataController {
  @Get(":connection/tables")
  async tables(@Param("connection") connection: string, @Req() request: Request, @Res() response: Response) {
    send(response, await dataTables(connection, request.headers, process.env));
  }

  @Post(":connection/query")
  async query(@Param("connection") connection: string, @Body() query: DataQuery, @Req() request: Request, @Res() response: Response) {
    send(response, await dataQuery(connection, query, request.headers, process.env));
  }
}

function send(response: Response, answer: DataAnswer) {
  response.status(answer.status);
  if (typeof answer.body === "string") response.type("text/plain").send(answer.body);
  else response.json(answer.body);
}
