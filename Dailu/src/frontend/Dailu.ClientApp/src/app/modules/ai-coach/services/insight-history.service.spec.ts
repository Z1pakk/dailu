import { TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { AiCoachApi } from '@ai-coach/api/ai-coach.api';
import { insightPeriods } from '@ai-coach/enums/insight-period.enum';
import { insightStatuses } from '@ai-coach/enums/insight-status.enum';
import { GetInsightsResponseModel } from '@ai-coach/models/responses/get-insights.response';
import { InsightModel } from '@ai-coach/models/insight.model';
import { InsightHistoryService } from './insight-history.service';

function insight(periodStart: string): InsightModel {
  return { period: insightPeriods.weekly, periodStart, status: insightStatuses.ready, title: 'Title', body: 'Body', habitId: null, hasHabits: true };
}

describe('InsightHistoryService', () => {
  let api: jasmine.SpyObj<AiCoachApi>;
  let service: InsightHistoryService;

  const weeks = () => service.$insights().map((i) => i.periodStart);

  beforeEach(() => {
    api = jasmine.createSpyObj<AiCoachApi>('AiCoachApi', ['getInsights']);
    TestBed.configureTestingModule({
      providers: [InsightHistoryService, { provide: AiCoachApi, useValue: api }],
    });
    service = TestBed.inject(InsightHistoryService);
  });

  it('should append the page before the oldest loaded week', () => {
    api.getInsights.and.returnValues(
      of({ insights: [insight('2026-12-14'), insight('2026-12-07')], hasMore: true }),
      of({ insights: [insight('2026-11-30')], hasMore: false }),
    );
    service.load(insightPeriods.weekly);
    expect(service.$hasMore()).toBeTrue();
    service.loadMore();
    expect(api.getInsights.calls.allArgs()).toEqual([[insightPeriods.weekly, null], [insightPeriods.weekly, '2026-12-07']]);
    expect(weeks()).toEqual(['2026-12-14', '2026-12-07', '2026-11-30']);
    expect(service.$hasMore()).toBeFalse();
  });

  it('should not send a second request while one is running', () => {
    api.getInsights.and.returnValue(new Subject<GetInsightsResponseModel>());
    service.load(insightPeriods.weekly);
    service.loadMore();
    expect(api.getInsights).toHaveBeenCalledTimes(1);
  });

  it('should keep the loaded weeks and allow a retry after an error', () => {
    api.getInsights.and.returnValues(
      of({ insights: [insight('2026-12-14')], hasMore: true }),
      throwError(() => new Error('offline')),
      of({ insights: [insight('2026-12-07')], hasMore: false }),
    );
    service.load(insightPeriods.weekly);
    service.loadMore();
    expect(service.$hasFailed()).toBeTrue();
    expect(weeks()).toEqual(['2026-12-14']);
    service.loadMore();
    expect(service.$hasFailed()).toBeFalse();
    expect(weeks()).toEqual(['2026-12-14', '2026-12-07']);
  });
});
