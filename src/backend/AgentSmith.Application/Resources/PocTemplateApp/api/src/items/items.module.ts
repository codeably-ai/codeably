import { Module } from "@nestjs/common";
import { TypeOrmModule } from "@nestjs/typeorm";
import { Item } from "./item.entity";
import { ItemsController } from "./items.controller";

@Module({ imports: [TypeOrmModule.forFeature([Item])], controllers: [ItemsController] })
export class ItemsModule {}
