import { SearchHitModel } from '@search/models/search-hit.model';

export interface SearchResponseModel {
  items: SearchHitModel[];
}
