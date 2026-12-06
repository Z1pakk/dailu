import { ValueOf } from '@shared/lib/types/value-of.type';

/** Mirrors `Search.Domain.Enums.SearchEntityType` (serialized as a number). */
export const searchEntityTypes = {
  habit: 1,
  tag: 2,
  habitEntry: 3,
} as const;

export type SearchEntityType = ValueOf<typeof searchEntityTypes>;
