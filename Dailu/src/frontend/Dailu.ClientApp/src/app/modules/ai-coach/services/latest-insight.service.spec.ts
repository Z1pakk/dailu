import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { AiCoachApi } from '@ai-coach/api/ai-coach.api';
import { insightPeriods } from '@ai-coach/enums/insight-period.enum';
import { InsightStatus, insightStatuses } from '@ai-coach/enums/insight-status.enum';
import { InsightModel } from '@ai-coach/models/insight.model';
import { MAX_POLLS, POLL_INTERVAL_MS, LatestInsightService } from './latest-insight.service';

function insight(status: InsightStatus): InsightModel {
  return { period: insightPeriods.weekly, periodStart: '2026-12-14', status, title: null, body: null, habitId: null, hasHabits: false };
}

describe('LatestInsightService', () => {
  let api: jasmine.SpyObj<AiCoachApi>;
  let service: LatestInsightService;

  beforeEach(() => {
    jasmine.clock().install();
    api = jasmine.createSpyObj<AiCoachApi>('AiCoachApi', ['getLatestInsight']);
    TestBed.configureTestingModule({
      providers: [LatestInsightService, { provide: AiCoachApi, useValue: api }],
    });
    service = TestBed.inject(LatestInsightService);
  });

  afterEach(() => jasmine.clock().uninstall());

  it('should call once when the insight is ready', () => {
    api.getLatestInsight.and.returnValue(of(insight(insightStatuses.ready)));
    service.load(insightPeriods.weekly);
    jasmine.clock().tick(POLL_INTERVAL_MS * 3);
    expect(service.$state()).toBe('ready');
    expect(api.getLatestInsight).toHaveBeenCalledTimes(1);
  });

  it('should poll while pending and stop when ready', () => {
    api.getLatestInsight.and.returnValues(
      of(insight(insightStatuses.pending)),
      of(insight(insightStatuses.ready)),
    );
    service.load(insightPeriods.weekly);
    expect(service.$state()).toBe('pending');
    jasmine.clock().tick(POLL_INTERVAL_MS * 3);
    expect(service.$state()).toBe('ready');
    expect(api.getLatestInsight).toHaveBeenCalledTimes(2);
  });

  it('should give up when it stays pending', () => {
    api.getLatestInsight.and.callFake(() => of(insight(insightStatuses.pending)));
    service.load(insightPeriods.weekly);
    for (let i = 0; i < MAX_POLLS + 5; i++) {
      jasmine.clock().tick(POLL_INTERVAL_MS);
    }
    expect(service.$state()).toBe('failed');
    expect(api.getLatestInsight).toHaveBeenCalledTimes(MAX_POLLS);
  });

  it('should fail when the request fails', () => {
    api.getLatestInsight.and.returnValue(throwError(() => new Error('offline')));
    service.load(insightPeriods.weekly);
    expect(service.$state()).toBe('failed');
  });

  it('should stop polling when destroyed', () => {
    api.getLatestInsight.and.callFake(() => of(insight(insightStatuses.pending)));
    service.load(insightPeriods.weekly);
    TestBed.resetTestingModule();
    jasmine.clock().tick(POLL_INTERVAL_MS * 3);
    expect(api.getLatestInsight).toHaveBeenCalledTimes(1);
  });
});
