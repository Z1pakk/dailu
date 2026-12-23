import { TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { AiCoachApi } from '@ai-coach/api/ai-coach.api';
import { insightPeriods } from '@ai-coach/enums/insight-period.enum';
import { InsightHabitModel } from '@ai-coach/models/insight-habit.model';
import { InsightHabitsService } from './insight-habits.service';

const habit: InsightHabitModel = { habitId: '1', name: 'Read', planned: 7, done: 4, doneBefore: 6, loggedDays: [1, 2] };

describe('InsightHabitsService', () => {
  let api: jasmine.SpyObj<AiCoachApi>;
  let service: InsightHabitsService;

  beforeEach(() => {
    api = jasmine.createSpyObj<AiCoachApi>('AiCoachApi', ['getInsightHabits']);
    TestBed.configureTestingModule({
      providers: [InsightHabitsService, { provide: AiCoachApi, useValue: api }],
    });
    service = TestBed.inject(InsightHabitsService);
  });

  it('should load the habits of the given week', () => {
    const answer = new Subject<InsightHabitModel[]>();
    api.getInsightHabits.and.returnValue(answer);
    service.load(insightPeriods.weekly, '2026-12-14');
    expect(service.$state()).toBe('loading');
    answer.next([habit]);
    expect(api.getInsightHabits).toHaveBeenCalledOnceWith(insightPeriods.weekly, '2026-12-14');
    expect(service.$state()).toBe('ready');
    expect(service.$habits()).toEqual([habit]);
  });

  it('should allow a retry after an error', () => {
    api.getInsightHabits.and.returnValues(
      throwError(() => new Error('offline')),
      of([habit]),
    );
    service.load(insightPeriods.weekly, '2026-12-14');
    expect(service.$state()).toBe('failed');
    service.load(insightPeriods.weekly, '2026-12-14');
    expect(service.$state()).toBe('ready');
  });
});
