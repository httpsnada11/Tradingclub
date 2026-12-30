import { TestBed } from '@angular/core/testing';
import { AcademyAdminApiService } from './academy-admin-api.service';
import { AcademyQuizFacade } from './academy-quiz.facade';

describe('AcademyQuizFacade', () => {
  let facade: AcademyQuizFacade;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [AcademyQuizFacade, { provide: AcademyAdminApiService, useValue: jasmine.createSpyObj('AcademyAdminApiService', ['getQuiz']) }],
    });
    facade = TestBed.inject(AcademyQuizFacade);
  });

  it('validates quiz scope, title and pass percent', () => {
    expect(facade.validateQuiz({ titleEn: '', passPercent: 0 })).toEqual({
      titleEn: 'English title is required.',
      scope: 'Choose a course or lesson.',
      passPercent: 'Pass percent must be between 1 and 100.',
    });
    expect(facade.validateQuiz({ titleEn: 'Checkpoint', courseId: 'course-1', passPercent: 70 })).toEqual({});
  });

  it('validates question text, options and correct answer', () => {
    expect(facade.validateQuestion({ textEn: '', options: [{ en: '', es: '' }], correctOptionIndex: 2 })).toEqual({
      textEn: 'English question text is required.',
      options: 'Add at least two options.',
    });
    expect(facade.validateQuestion({ textEn: 'Q', options: [{ en: 'A', es: '' }, { en: '', es: 'B' }], correctOptionIndex: 1 })).toEqual({
      optionsEn: 'Every option needs English text.',
    });
    expect(facade.validateQuestion({ textEn: 'Q', options: [{ en: 'A', es: '' }, { en: 'B', es: '' }], correctOptionIndex: 1 })).toEqual({});
  });

  it('normalizes stored options from objects or strings', () => {
    expect(facade.normalizeOptions([{ en: 'A', es: 'Uno' }, 'B'])).toEqual([
      { en: 'A', es: 'Uno' },
      { en: 'B', es: 'B' },
    ]);
    expect(facade.normalizeOptions(null)).toEqual([]);
  });
});
