import { Body, Controller, Delete, Get, HttpCode, Param, Post } from "@nestjs/common";
import { InjectRepository } from "@nestjs/typeorm";
import type { Repository } from "typeorm";
import { Item } from "./item.entity";

/** /api/items: the example data of the template, kept in the database when DB_PROVIDER names one. */
@Controller("items")
export class ItemsController {
  constructor(@InjectRepository(Item) private readonly items: Repository<Item>) {}

  @Get()
  list() {
    return this.items.find({ order: { createdAt: "ASC" } });
  }

  @Post()
  add(@Body() body: { text?: string }) {
    return this.items.save(this.items.create({ text: String(body.text ?? "").slice(0, 500) }));
  }

  @Delete(":id")
  @HttpCode(204)
  async remove(@Param("id") id: string) {
    await this.items.delete(id);
  }
}
