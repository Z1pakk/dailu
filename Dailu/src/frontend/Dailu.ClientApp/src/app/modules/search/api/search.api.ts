import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '@environment';
import { httpContext } from '@shared/lib/api/context/http-request.context';
import { SearchEntityType } from '@search/enums/search-entity-type.enum';
import { SearchResponseModel } from '@search/models/responses/search.response';

@Injectable({
  providedIn: 'root',
})
export class SearchApi {
  private readonly _http = inject(HttpClient);

  private readonly baseUrl = environment.apiUrl;

  /**
   * `GET /search?q=&types=&types=&take=`. No `types` = search everything.
   * Search-as-you-type fires often, so failures stay quiet (the UI shows its own state).
   */
  public search(q: string, take: number, types: SearchEntityType[] = []): Observable<SearchResponseModel> {
    let params = new HttpParams().set('q', q).set('take', take);
    for (const type of types) {
      params = params.append('types', type);
    }

    return this._http.get<SearchResponseModel>(`${this.baseUrl}/search`, {
      params,
      context: httpContext().showErrorNotification(false).build(),
    });
  }
}
