import { HttpErrorResponse } from '@angular/common/http';
import { type ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';
import { requireElement } from '../../../../shared/ui/testing/dom.testing';
import { openOptionList, optionLabels } from '../../../../shared/ui/testing/option-list.testing';
import { ResourcePoolApiService } from '../../data-access/resource-pool-api.service';
import { ResourcePoolStatusStore } from '../../data-access/resource-pool-status.store';
import { SkillAliasStore } from '../../data-access/skill-alias.store';
import {
  type PoolSkill,
  type SkillAliasGroup,
  type SkillAliasSuggestionsResponse,
} from '../../models/skill-alias.model';
import { SkillsPageComponent } from './skills-page.component';

const priyaOnly: PoolSkill[] = [
  { name: '.NET', holderCount: 1, aliasGroupId: null, aliases: [] },
  { name: 'ASP.NET Core', holderCount: 1, aliasGroupId: null, aliases: [] },
  { name: 'C#', holderCount: 3, aliasGroupId: null, aliases: [] },
];
const grouped: PoolSkill[] = [
  { name: '.NET', holderCount: 3, aliasGroupId: 'g-1', aliases: ['C#', 'ASP.NET Core'] },
];

const dotNet: SkillAliasGroup = {
  id: 'g-1',
  canonicalName: '.NET',
  aliases: ['C#', 'ASP.NET Core'],
  status: 'Suggested',
};
const js: SkillAliasGroup = {
  id: 'g-2',
  canonicalName: 'JS',
  aliases: ['JavaScript'],
  status: 'Suggested',
};
const rejected: SkillAliasGroup = {
  id: 'g-9',
  canonicalName: 'Old',
  aliases: ['X'],
  status: 'Rejected',
};

function problem(status: number, extra: Record<string, unknown> = {}): HttpErrorResponse {
  return new HttpErrorResponse({ status, error: { title: 'Problem', status, ...extra } });
}

describe('SkillsPageComponent', () => {
  const api = {
    getPoolSkills: vi.fn<ResourcePoolApiService['getPoolSkills']>(),
    listAliasGroups: vi.fn<ResourcePoolApiService['listAliasGroups']>(),
    createAliasGroup: vi.fn<ResourcePoolApiService['createAliasGroup']>(),
    updateAliasGroup: vi.fn<ResourcePoolApiService['updateAliasGroup']>(),
    deleteAliasGroup: vi.fn<ResourcePoolApiService['deleteAliasGroup']>(),
    confirmAliasGroup: vi.fn<ResourcePoolApiService['confirmAliasGroup']>(),
    rejectAliasGroup: vi.fn<ResourcePoolApiService['rejectAliasGroup']>(),
    suggestAliases: vi.fn<ResourcePoolApiService['suggestAliases']>(),
  };
  let fixture: ComponentFixture<SkillsPageComponent>;

  function root(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function text(element: Element | null | undefined): string {
    return (element?.textContent ?? '').replace(/\s+/g, ' ').trim();
  }

  function status(): string | null {
    return TestBed.inject(ResourcePoolStatusStore).message();
  }

  function rowNames(): string[] {
    return Array.from(root().querySelectorAll('rm-skills-panel li .name')).map((name) =>
      text(name),
    );
  }

  function holders(): string[] {
    return Array.from(root().querySelectorAll('rm-skills-panel li .holders')).map((h) => text(h));
  }

  function cardNames(): string[] {
    return Array.from(root().querySelectorAll('rm-alias-suggestions li h3')).map((h) => text(h));
  }

  function named(label: string): HTMLButtonElement {
    const found = Array.from(root().querySelectorAll('button')).find(
      (candidate) => candidate.getAttribute('aria-label') === label,
    );
    if (found === undefined) {
      throw new Error(`No button named "${label}"`);
    }
    return found;
  }

  function labelled(label: string): HTMLButtonElement {
    const found = Array.from(root().querySelectorAll('button')).find(
      (candidate) => text(candidate) === label,
    );
    if (found === undefined) {
      throw new Error(`No button "${label}"`);
    }
    return found;
  }

  function deleteDialogButton(label: string): HTMLButtonElement {
    const found = Array.from(root().querySelectorAll('rm-confirm-dialog footer button')).find(
      (candidate) => text(candidate) === label,
    );
    if (!(found instanceof HTMLButtonElement)) {
      throw new Error(`No "${label}" button in the confirm dialog.`);
    }
    return found;
  }

  async function click(button: HTMLElement): Promise<void> {
    button.click();
    await fixture.whenStable();
  }

  async function type(input: HTMLInputElement, value: string): Promise<void> {
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  async function open(
    groups: SkillAliasGroup[] = [],
    skills: PoolSkill[] = priyaOnly,
  ): Promise<void> {
    api.getPoolSkills.mockReturnValue(of({ skills }));
    api.listAliasGroups.mockReturnValue(of(groups));
    fixture = TestBed.createComponent(SkillsPageComponent);
    await fixture.whenStable();
  }

  afterEach(() => {
    vi.restoreAllMocks();
  });

  beforeEach(() => {
    Object.values(api).forEach((method) => {
      method.mockReset();
    });
    TestBed.configureTestingModule({
      providers: [
        ResourcePoolStatusStore,
        SkillAliasStore,
        { provide: ResourcePoolApiService, useValue: api },
      ],
    });
  });

  describe('the one scroll root', () => {
    function scrollRoots(): Element[] {
      return Array.from(root().querySelectorAll('[data-scroll-root]'));
    }

    it('is single and holds both panels when the lists are populated', async () => {
      await open([dotNet], grouped);

      expect(scrollRoots()).toHaveLength(1);
      expect(scrollRoots()[0]?.querySelectorAll('rm-fit-panel')).toHaveLength(2);
    });

    it('is single when there are no skills', async () => {
      await open([], []);

      expect(scrollRoots()).toHaveLength(1);
    });

    it('is single while loading', async () => {
      api.getPoolSkills.mockReturnValue(new Subject());
      api.listAliasGroups.mockReturnValue(new Subject());
      fixture = TestBed.createComponent(SkillsPageComponent);
      await fixture.whenStable();

      expect(scrollRoots()).toHaveLength(1);
    });

    it('is single when a request fails', async () => {
      api.getPoolSkills.mockReturnValue(throwError(() => problem(500)));
      api.listAliasGroups.mockReturnValue(of([]));
      fixture = TestBed.createComponent(SkillsPageComponent);
      await fixture.whenStable();

      expect(scrollRoots()).toHaveLength(1);
    });

    it('keeps the h1 and the actions outside it, so they stay put while the lists scroll', async () => {
      await open();

      const root0 = scrollRoots()[0];
      const header = requireElement(root(), '[rmViewHeader]', HTMLElement);
      const actions = requireElement(root(), '[rmViewSummary] .actions', HTMLElement);

      expect(header.querySelector('h1')?.textContent.trim()).toBe('Skills');
      expect(root0.contains(header)).toBe(false);
      expect(root0.contains(actions)).toBe(false);
    });
  });

  describe('loading', () => {
    it('has its status region before loading starts and shows the loading label in it', async () => {
      api.getPoolSkills.mockReturnValue(new Subject());
      api.listAliasGroups.mockReturnValue(new Subject());
      fixture = TestBed.createComponent(SkillsPageComponent);
      await fixture.whenStable();

      const region = requireElement(root(), '[role="status"]', HTMLElement);

      expect(text(region)).toBe('Loading skills and aliases…');
      expect(region.classList.contains('visually-hidden')).toBe(true);
      expect(root().querySelector('[rmViewSummary] .actions')).toBeNull();
    });

    it('shows the error state with Try again when a request fails, and reloads on Try again', async () => {
      api.getPoolSkills.mockReturnValue(throwError(() => problem(500)));
      api.listAliasGroups.mockReturnValue(of([]));
      fixture = TestBed.createComponent(SkillsPageComponent);
      await fixture.whenStable();

      const alert = requireElement(root(), '[role="alert"]', HTMLElement);

      expect(text(alert)).toContain('Could not load skills and aliases');
      expect(text(alert)).toContain(
        'The PlanForge API did not respond. Check that it is running, then try again.',
      );
      expect(root().querySelector('[rmViewSummary] .actions')).toBeNull();

      api.getPoolSkills.mockReturnValue(of({ skills: priyaOnly }));
      await click(requireElement(alert, 'button', HTMLButtonElement));

      expect(rowNames()).toEqual(['.NET', 'ASP.NET Core', 'C#']);
      expect(document.activeElement).toBe(requireElement(root(), 'h1', HTMLElement));
    });

    it('shows the empty skills text and both actions when there are no skills', async () => {
      await open([], []);

      expect(text(root())).toContain('No skills yet');
      expect(text(root())).toContain('Skills appear here when team members have them.');
      expect(labelled('Suggest aliases')).toBeTruthy();
      expect(labelled('Create alias group')).toBeTruthy();
    });

    it('renders the skills in the order the API sends them, with the API counts', async () => {
      await open();

      expect(rowNames()).toEqual(['.NET', 'ASP.NET Core', 'C#']);
      expect(holders()).toEqual(['1 holder', '1 holder', '3 holders']);
    });
  });

  describe('structure', () => {
    it('has the page h1, the two panels as h2 and the card names as h3', async () => {
      await open([dotNet]);

      const h1s = Array.from(root().querySelectorAll('h1')).map((h) => text(h));
      const h2s = Array.from(root().querySelectorAll('h2'))
        .filter((h) => h.closest('dialog') === null)
        .map((h) => text(h));

      expect(h1s).toEqual(['Skills']);
      expect(h2s).toEqual(['Alias suggestions to review', 'Skills in the pool']);
      expect(Array.from(root().querySelectorAll('h3')).map((h) => text(h))).toEqual(['.NET']);
      expect(root().querySelectorAll('rm-fit-panel')).toHaveLength(2);
    });

    it('keeps the empty-skills state one level under the Skills in the pool heading', async () => {
      await open([], []);

      const empty = requireElement(root(), 'rm-skills-panel rm-empty-state h3', HTMLElement);

      expect(text(empty)).toBe('No skills yet');
      expect(root().querySelector('rm-skills-panel rm-empty-state h2')).toBeNull();
    });

    it('puts the suggest alert one level under the Alias suggestions heading', async () => {
      await open();
      api.suggestAliases.mockReturnValue(
        throwError(() => problem(503, { code: 'SkillAliases.LlmNotConfigured' })),
      );
      await click(labelled('Suggest aliases'));

      const alert = requireElement(root(), 'rm-alias-suggestions [role="alert"] h3', HTMLElement);

      expect(text(alert)).toBe('Suggestions are not available');
    });

    it('puts the load error under the page h1 as an h2', async () => {
      api.getPoolSkills.mockReturnValue(throwError(() => problem(500)));
      api.listAliasGroups.mockReturnValue(of([]));
      fixture = TestBed.createComponent(SkillsPageComponent);
      await fixture.whenStable();

      const heading = requireElement(root(), '[role="alert"] h2', HTMLElement);

      expect(text(heading)).toBe('Could not load skills and aliases');
      expect(root().querySelector('rm-fit-panel')).toBeNull();
    });

    it('leaves both panels without a region role or a tab stop: the view scrolls, not the panels', async () => {
      await open([dotNet], grouped);

      const bodies = Array.from(root().querySelectorAll('rm-fit-panel .body'));

      expect(bodies).toHaveLength(2);
      for (const body of bodies) {
        expect(body.hasAttribute('tabindex')).toBe(false);
        expect(body.hasAttribute('role')).toBe(false);
      }
    });

    it('introduces the section and puts Suggest aliases before Create alias group', async () => {
      await open();

      expect(text(root().querySelector('.intro'))).toBe(
        'Skills that mean the same thing count as one once you confirm them as an alias group. Planning uses confirmed groups only.',
      );
      const actions = Array.from(root().querySelectorAll('.actions button')).map((b) => text(b));

      expect(actions).toEqual(['Suggest aliases', 'Create alias group']);
    });
  });

  describe('alias suggestions', () => {
    it('shows one card per Suggested group and never a Rejected one', async () => {
      await open([js, rejected, dotNet]);

      expect(cardNames()).toEqual(['JS', '.NET']);
    });

    it('changes no row of the skills panel (AC 4)', async () => {
      await open([dotNet]);

      expect(rowNames()).toEqual(['.NET', 'ASP.NET Core', 'C#']);
      expect(holders()[0]).toBe('1 holder');
    });
  });

  describe('Suggest aliases', () => {
    const response: SkillAliasSuggestionsResponse = {
      createdGroups: [dotNet],
      consideredSkillCount: 3,
      discardedGroupCount: 0,
    };

    it('shows Suggesting… and the progress label while in flight, keeping the cards usable', async () => {
      await open([js]);
      const pending = new Subject<SkillAliasSuggestionsResponse>();
      api.suggestAliases.mockReturnValue(pending);

      await click(labelled('Suggest aliases'));

      const button = labelled('Suggesting…');

      expect(button.getAttribute('aria-disabled')).toBe('true');
      expect(text(requireElement(root(), '[role="status"]', HTMLElement))).toBe(
        'Asking the AI model for alias suggestions… This can take a few seconds.',
      );
      expect(cardNames()).toEqual(['JS']);
      expect(named('Reject alias group JS').getAttribute('aria-disabled')).toBeNull();
    });

    it('posts to the suggestions route, reloads, shows the new card and announces it, counts unchanged (AC 1)', async () => {
      await open([js]);
      api.suggestAliases.mockReturnValue(of(response));
      api.listAliasGroups.mockReturnValue(of([js, dotNet]));
      labelled('Suggest aliases').focus();

      await click(labelled('Suggest aliases'));

      expect(api.suggestAliases).toHaveBeenCalledTimes(1);
      expect(cardNames()).toEqual(['JS', '.NET']);
      expect(holders()[0]).toBe('1 holder');
      expect(status()).toBe(
        'The assistant suggested 1 alias group. Review it under Alias suggestions to review.',
      );
      expect(document.activeElement).toBe(labelled('Suggest aliases'));
    });

    it('says so when there is nothing new, and still shows the cards', async () => {
      await open([js]);
      api.suggestAliases.mockReturnValue(
        of({ createdGroups: [], consideredSkillCount: 1, discardedGroupCount: 1 }),
      );

      await click(labelled('Suggest aliases'));

      expect(status()).toBe(
        'No new suggestions for the 1 skill not yet in a group. 1 suggestion was left out because it repeated or overlapped an existing group.',
      );
      expect(cardNames()).toEqual(['JS']);
    });

    it('shows the no-AI-model alert for 503 LlmNotConfigured and opens the form from its button (AC 6)', async () => {
      await open();
      api.suggestAliases.mockReturnValue(
        throwError(() => problem(503, { code: 'SkillAliases.LlmNotConfigured' })),
      );
      await click(labelled('Suggest aliases'));

      const alert = requireElement(root(), 'rm-alias-suggestions [role="alert"]', HTMLElement);

      expect(text(alert)).toContain('Suggestions are not available');
      expect(text(alert)).toContain(
        'Suggestions need an AI model, and none is configured. You can still create groups by hand.',
      );
      expect(rowNames()).toEqual(['.NET', 'ASP.NET Core', 'C#']);

      await click(requireElement(alert, 'button', HTMLButtonElement));

      expect(requireElement(root(), 'dialog h2', HTMLElement).textContent.trim()).toBe(
        'Create alias group',
      );
      expect(root().querySelector('rm-alias-suggestions [role="alert"]')).toBeNull();
    });

    it.each([
      ['SkillAliases.LlmUnavailable', 'The AI model did not respond. Try again later.'],
      [
        'SkillAliases.InvalidModelResponse',
        'The AI model gave an answer that could not be used. Try again.',
      ],
    ])(
      'shows "No suggestions this time" for %s, from the code and not the detail',
      async (code, message) => {
        await open();
        api.suggestAliases.mockReturnValue(
          throwError(() => problem(503, { detail: 'Something else', code })),
        );

        await click(labelled('Suggest aliases'));

        const alert = requireElement(root(), 'rm-alias-suggestions [role="alert"]', HTMLElement);

        expect(text(alert)).toContain('No suggestions this time');
        expect(text(alert)).toContain(message);
        expect(text(alert)).not.toContain('Something else');
      },
    );

    it('shows the network message and asks again with Try again', async () => {
      await open();
      api.suggestAliases.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
      await click(labelled('Suggest aliases'));

      const alert = requireElement(root(), 'rm-alias-suggestions [role="alert"]', HTMLElement);

      expect(text(alert)).toContain(
        'The PlanForge API did not respond. Check that it is running, then try again.',
      );

      api.suggestAliases.mockReturnValue(of(response));
      api.listAliasGroups.mockReturnValue(of([dotNet]));
      await click(requireElement(alert, 'button', HTMLButtonElement));

      expect(api.suggestAliases).toHaveBeenCalledTimes(2);
      expect(root().querySelector('rm-alias-suggestions [role="alert"]')).toBeNull();
      expect(cardNames()).toEqual(['.NET']);
    });

    it('moves focus to Suggest aliases when Try again removes the alert', async () => {
      await open();
      api.suggestAliases.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
      await click(labelled('Suggest aliases'));
      const tryAgain = requireElement(
        root(),
        'rm-alias-suggestions [role="alert"] button',
        HTMLButtonElement,
      );
      tryAgain.focus();

      api.suggestAliases.mockReturnValue(of(response));
      api.listAliasGroups.mockReturnValue(of([dotNet]));
      await click(tryAgain);

      expect(document.activeElement).toBe(labelled('Suggest aliases'));
    });

    it('keeps focus on Suggest aliases when the retry fails again and a new alert appears', async () => {
      await open();
      api.suggestAliases.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
      await click(labelled('Suggest aliases'));

      await click(
        requireElement(root(), 'rm-alias-suggestions [role="alert"] button', HTMLButtonElement),
      );

      expect(root().querySelector('rm-alias-suggestions [role="alert"]')).not.toBeNull();
      expect(document.activeElement).toBe(labelled('Suggest aliases'));
    });
  });

  describe('when a reload fails after an action', () => {
    it('focuses the section heading after Confirm', async () => {
      await open([dotNet]);
      api.confirmAliasGroup.mockReturnValue(of({ ...dotNet, status: 'Confirmed' }));
      api.getPoolSkills.mockReturnValue(throwError(() => problem(500)));

      await click(named('Confirm alias group .NET'));

      expect(root().querySelector('rm-alias-suggestions')).toBeNull();
      expect(document.activeElement).toBe(requireElement(root(), 'h1', HTMLElement));
    });

    it('focuses the section heading after Delete', async () => {
      await open([{ ...dotNet, status: 'Confirmed' }], grouped);
      api.deleteAliasGroup.mockReturnValue(of(null));
      api.getPoolSkills.mockReturnValue(throwError(() => problem(500)));

      await click(named('Delete alias group .NET'));
      await click(deleteDialogButton('Delete'));

      expect(document.activeElement).toBe(requireElement(root(), 'h1', HTMLElement));
    });
  });

  describe('Confirm (AC 2)', () => {
    it('confirms, reloads, shows .NET with 3 holders and no separate C# or ASP.NET Core row', async () => {
      await open([dotNet]);
      api.confirmAliasGroup.mockReturnValue(of({ ...dotNet, status: 'Confirmed' }));
      api.getPoolSkills.mockReturnValue(of({ skills: grouped }));
      api.listAliasGroups.mockReturnValue(of([{ ...dotNet, status: 'Confirmed' }]));

      await click(named('Confirm alias group .NET'));

      expect(api.confirmAliasGroup).toHaveBeenCalledWith('g-1');
      expect(cardNames()).toEqual([]);
      expect(rowNames()).toEqual(['.NET']);
      expect(holders()).toEqual(['3 holders']);
      expect(text(root().querySelector('rm-skills-panel .aliases'))).toBe(
        'Alias group. Also counts: C#, ASP.NET Core',
      );
      expect(status()).toBe('Confirmed the alias group .NET. Skill counts are updated.');
    });

    it('scrolls the confirmed group row into view without moving focus', async () => {
      await open([dotNet]);
      const scrollIntoView = vi.spyOn(Element.prototype, 'scrollIntoView');
      api.confirmAliasGroup.mockReturnValue(of({ ...dotNet, status: 'Confirmed' }));
      api.getPoolSkills.mockReturnValue(of({ skills: grouped }));
      api.listAliasGroups.mockReturnValue(of([{ ...dotNet, status: 'Confirmed' }]));

      await click(named('Confirm alias group .NET'));

      const row = requireElement(
        root(),
        'rm-skills-panel li[data-row-group-id="g-1"]',
        HTMLElement,
      );
      expect(scrollIntoView.mock.contexts).toContain(row);
      expect(scrollIntoView).toHaveBeenCalledWith({ block: 'nearest' });
    });

    it('shows Confirming… while in flight', async () => {
      await open([dotNet]);
      api.confirmAliasGroup.mockReturnValue(new Subject());

      await click(named('Confirm alias group .NET'));

      expect(labelled('Confirming…').getAttribute('aria-disabled')).toBe('true');
    });

    it('moves focus to the Confirm of the card now in that position', async () => {
      await open([dotNet, js]);
      api.confirmAliasGroup.mockReturnValue(of({ ...dotNet, status: 'Confirmed' }));
      api.listAliasGroups.mockReturnValue(of([{ ...dotNet, status: 'Confirmed' }, js]));

      await click(named('Confirm alias group .NET'));

      expect(document.activeElement).toBe(named('Confirm alias group JS'));
    });

    it('moves focus to the previous card when the last card is handled', async () => {
      await open([dotNet, js]);
      api.confirmAliasGroup.mockReturnValue(of({ ...js, status: 'Confirmed' }));
      api.listAliasGroups.mockReturnValue(of([dotNet, { ...js, status: 'Confirmed' }]));

      await click(named('Confirm alias group JS'));

      expect(document.activeElement).toBe(named('Confirm alias group .NET'));
    });

    it('moves focus to the suggestions heading when no card is left', async () => {
      await open([dotNet]);
      api.confirmAliasGroup.mockReturnValue(of({ ...dotNet, status: 'Confirmed' }));
      api.listAliasGroups.mockReturnValue(of([{ ...dotNet, status: 'Confirmed' }]));

      await click(named('Confirm alias group .NET'));

      expect(document.activeElement).toBe(
        requireElement(root(), 'rm-alias-suggestions h2', HTMLElement),
      );
    });

    it('shows the API text of a 409 under the card, keeps it, and leaves focus on the button (AC 5)', async () => {
      await open([dotNet]);
      const message = "'C#' is already in the confirmed group 'Cloud'.";
      api.confirmAliasGroup.mockReturnValue(
        throwError(() =>
          problem(409, {
            detail: message,
            code: 'SkillAliases.SkillAlreadyInConfirmedGroup',
          }),
        ),
      );
      const button = named('Confirm alias group .NET');
      button.focus();

      await click(button);

      expect(
        text(requireElement(root(), 'rm-alias-suggestions li [role="alert"]', HTMLElement)),
      ).toBe(`Error: ${message}`);
      expect(cardNames()).toEqual(['.NET']);
      expect(document.activeElement).toBe(button);
    });

    it('reloads and says it was already handled on a 409 NotSuggested', async () => {
      await open([dotNet]);
      api.confirmAliasGroup.mockReturnValue(
        throwError(() => problem(409, { code: 'SkillAliases.NotSuggested' })),
      );
      api.listAliasGroups.mockReturnValue(of([]));

      await click(named('Confirm alias group .NET'));

      expect(status()).toBe('This suggestion was already handled. The list is up to date.');
      expect(cardNames()).toEqual([]);
    });
  });

  describe('Reject', () => {
    it('calls the API at once with no dialog, then hides the card', async () => {
      await open([dotNet, js]);
      api.rejectAliasGroup.mockReturnValue(of({ ...dotNet, status: 'Rejected' }));
      api.listAliasGroups.mockReturnValue(of([{ ...dotNet, status: 'Rejected' }, js]));

      await click(named('Reject alias group .NET'));

      expect(api.rejectAliasGroup).toHaveBeenCalledWith('g-1');
      expect(root().querySelector('dialog[open]')).toBeNull();
      expect(cardNames()).toEqual(['JS']);
      expect(status()).toBe('Rejected the suggestion .NET. It will not be suggested again.');
    });

    it('shows Rejecting… while in flight', async () => {
      await open([dotNet]);
      api.rejectAliasGroup.mockReturnValue(new Subject());

      await click(named('Reject alias group .NET'));

      expect(labelled('Rejecting…').getAttribute('aria-disabled')).toBe('true');
    });

    it('shows a retry line under the card on a network failure', async () => {
      await open([dotNet]);
      api.rejectAliasGroup.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));

      await click(named('Reject alias group .NET'));

      expect(
        text(requireElement(root(), 'rm-alias-suggestions li [role="alert"]', HTMLElement)),
      ).toBe('Error: Could not reject the suggestion .NET. Try again.');
    });

    it('reloads and says the group no longer exists on a 404', async () => {
      await open([dotNet]);
      api.rejectAliasGroup.mockReturnValue(throwError(() => problem(404)));
      api.listAliasGroups.mockReturnValue(of([]));

      await click(named('Reject alias group .NET'));

      expect(status()).toBe('This alias group no longer exists.');
      expect(cardNames()).toEqual([]);
    });
  });

  describe('Edit a suggestion (AC 7)', () => {
    it('opens the form with the suggestion values, saves with PUT only, and keeps it a suggestion', async () => {
      await open([dotNet]);
      await click(named('Edit alias group .NET'));
      const nameField = requireElement(root(), 'dialog input[id$="-name"]', HTMLInputElement);

      expect(nameField.value).toBe('.NET');
      expect(text(requireElement(root(), 'dialog h2', HTMLElement))).toBe('Edit suggestion .NET');

      await type(nameField, 'Dotnet');
      const edited = { ...dotNet, canonicalName: 'Dotnet' };
      api.updateAliasGroup.mockReturnValue(of(edited));
      api.listAliasGroups.mockReturnValue(of([edited]));
      await click(labelled('Save'));

      expect(api.updateAliasGroup).toHaveBeenCalledWith('g-1', {
        canonicalName: 'Dotnet',
        aliases: ['C#', 'ASP.NET Core'],
      });
      expect(api.confirmAliasGroup).not.toHaveBeenCalled();
      expect(cardNames()).toEqual(['Dotnet']);
      expect(status()).toBe('Saved changes to the suggestion Dotnet.');
      expect(root().querySelector('dialog[open]')).toBeNull();
    });

    it('confirms with a separate POST afterwards', async () => {
      await open([dotNet]);
      api.confirmAliasGroup.mockReturnValue(of({ ...dotNet, status: 'Confirmed' }));
      api.listAliasGroups.mockReturnValue(of([{ ...dotNet, status: 'Confirmed' }]));

      await click(named('Confirm alias group .NET'));

      expect(api.updateAliasGroup).not.toHaveBeenCalled();
      expect(api.confirmAliasGroup).toHaveBeenCalledWith('g-1');
    });

    it("returns focus to that card's Edit after saving", async () => {
      await open([dotNet]);
      await click(named('Edit alias group .NET'));
      api.updateAliasGroup.mockReturnValue(of(dotNet));

      await click(labelled('Save'));

      expect(document.activeElement).toBe(named('Edit alias group .NET'));
    });

    it("returns focus to that card's Edit after Cancel", async () => {
      await open([dotNet]);
      await click(named('Edit alias group .NET'));

      await click(labelled('Cancel'));

      expect(document.activeElement).toBe(named('Edit alias group .NET'));
    });
  });

  describe('Create alias group (AC 10)', () => {
    it('creates a confirmed group with the typed values and shows its total', async () => {
      await open();
      await click(labelled('Create alias group'));
      await type(requireElement(root(), 'dialog input[id$="-name"]', HTMLInputElement), '.NET');
      await type(requireElement(root(), 'dialog input[id$="-alias-1"]', HTMLInputElement), 'C#');
      await click(labelled('Add alias'));
      await type(
        requireElement(root(), 'dialog input[id$="-alias-2"]', HTMLInputElement),
        'ASP.NET Core',
      );
      api.createAliasGroup.mockReturnValue(of({ ...dotNet, status: 'Confirmed' }));
      api.getPoolSkills.mockReturnValue(of({ skills: grouped }));
      api.listAliasGroups.mockReturnValue(of([{ ...dotNet, status: 'Confirmed' }]));

      await click(labelled('Create group'));

      expect(api.createAliasGroup).toHaveBeenCalledWith({
        canonicalName: '.NET',
        aliases: ['C#', 'ASP.NET Core'],
      });
      expect(holders()).toEqual(['3 holders']);
      expect(status()).toBe('Created the alias group .NET. Skill counts are updated.');
      expect(document.activeElement).toBe(labelled('Create alias group'));
    });

    it('scrolls the new group row into view, leaving focus on Create alias group', async () => {
      await open();
      const scrollIntoView = vi.spyOn(Element.prototype, 'scrollIntoView');
      await click(labelled('Create alias group'));
      await type(requireElement(root(), 'dialog input[id$="-name"]', HTMLInputElement), '.NET');
      await type(requireElement(root(), 'dialog input[id$="-alias-1"]', HTMLInputElement), 'C#');
      api.createAliasGroup.mockReturnValue(of({ ...dotNet, status: 'Confirmed' }));
      api.getPoolSkills.mockReturnValue(of({ skills: grouped }));
      api.listAliasGroups.mockReturnValue(of([{ ...dotNet, status: 'Confirmed' }]));

      await click(labelled('Create group'));

      const row = requireElement(
        root(),
        'rm-skills-panel li[data-row-group-id="g-1"]',
        HTMLElement,
      );
      expect(scrollIntoView.mock.contexts).toContain(row);
      expect(document.activeElement).toBe(labelled('Create alias group'));
    });

    it('keeps the dialog open with the API errors and the draft when the API says no', async () => {
      await open();
      await click(labelled('Create alias group'));
      await type(requireElement(root(), 'dialog input[id$="-name"]', HTMLInputElement), '.NET');
      const pending = new Subject<SkillAliasGroup>();
      api.createAliasGroup.mockReturnValue(pending);

      await click(labelled('Create group'));
      pending.error(problem(400, { errors: { 'aliases[0]': ['Enter a skill name.'] } }));
      await fixture.whenStable();

      await vi.waitFor(() => {
        fixture.detectChanges();
        expect(text(requireElement(root(), 'dialog rm-error-summary li', HTMLElement))).toBe(
          'Alias 1: Enter a skill name.',
        );
      });
      expect(requireElement(root(), 'dialog input[id$="-name"]', HTMLInputElement).value).toBe(
        '.NET',
      );
    });

    it('offers the pool skill names and aliases while typing', async () => {
      await open([], grouped);
      await click(labelled('Create alias group'));

      const field = requireElement(root(), 'dialog rm-combobox-field', HTMLElement);
      await openOptionList(field);
      const options = optionLabels(field);

      expect(options).toEqual(['.NET', 'C#', 'ASP.NET Core']);
    });
  });

  describe('confirmed groups', () => {
    const confirmedGroup = { ...dotNet, status: 'Confirmed' as const };

    it("edits a confirmed group with PUT, and returns focus to that row's Edit", async () => {
      await open([confirmedGroup], grouped);
      await click(named('Edit alias group .NET'));

      expect(text(requireElement(root(), 'dialog h2', HTMLElement))).toBe('Edit alias group .NET');

      api.updateAliasGroup.mockReturnValue(of(confirmedGroup));
      await click(labelled('Save'));

      expect(api.updateAliasGroup).toHaveBeenCalledWith('g-1', {
        canonicalName: '.NET',
        aliases: ['C#', 'ASP.NET Core'],
      });
      expect(status()).toBe('Saved changes to the alias group .NET. Skill counts are updated.');
      expect(document.activeElement).toBe(named('Edit alias group .NET'));
    });

    it('replaces the form with "no longer exists" on a 404, and Close reloads and focuses the skills heading', async () => {
      await open([confirmedGroup], grouped);
      await click(named('Edit alias group .NET'));
      api.updateAliasGroup.mockReturnValue(throwError(() => problem(404)));
      await click(labelled('Save'));

      expect(text(requireElement(root(), 'dialog', HTMLElement))).toContain(
        'This alias group no longer exists, so your changes were not saved.',
      );

      api.listAliasGroups.mockClear();
      api.listAliasGroups.mockReturnValue(of([]));
      api.getPoolSkills.mockReturnValue(of({ skills: priyaOnly }));
      await click(labelled('Close'));

      expect(api.listAliasGroups).toHaveBeenCalledTimes(1);
      expect(rowNames()).toEqual(['.NET', 'ASP.NET Core', 'C#']);
      expect(document.activeElement).toBe(
        requireElement(root(), 'rm-skills-panel h2', HTMLElement),
      );
    });

    it('asks before deleting, naming the aliases, focusing Cancel, and calls nothing yet', async () => {
      await open([confirmedGroup], grouped);

      await click(named('Delete alias group .NET'));

      const dialog = requireElement(root(), 'rm-confirm-dialog dialog', HTMLDialogElement);

      expect(dialog.open).toBe(true);
      expect(text(requireElement(dialog, 'h2', HTMLElement))).toBe('Delete the alias group .NET?');
      expect(text(requireElement(dialog, '.message', HTMLElement))).toBe(
        'C# and ASP.NET Core will be counted as separate skills again. Team members keep their skills.',
      );
      expect(api.deleteAliasGroup).not.toHaveBeenCalled();
      expect(text(document.activeElement)).toBe('Cancel');
    });

    it("returns focus to that row's Delete when the delete is cancelled", async () => {
      await open([confirmedGroup], grouped);
      await click(named('Delete alias group .NET'));

      await click(deleteDialogButton('Cancel'));

      expect(api.deleteAliasGroup).not.toHaveBeenCalled();
      expect(document.activeElement).toBe(named('Delete alias group .NET'));
    });

    it('deletes, shows the skills counted separately again and focuses the skills heading', async () => {
      await open([confirmedGroup], grouped);
      await click(named('Delete alias group .NET'));
      api.deleteAliasGroup.mockReturnValue(of(null));
      api.getPoolSkills.mockReturnValue(of({ skills: priyaOnly }));
      api.listAliasGroups.mockReturnValue(of([]));

      await click(deleteDialogButton('Delete'));

      expect(api.deleteAliasGroup).toHaveBeenCalledWith('g-1');
      expect(holders()).toEqual(['1 holder', '1 holder', '3 holders']);
      expect(status()).toBe(
        'Deleted the alias group .NET. Its skills are counted separately again.',
      );
      expect(document.activeElement).toBe(
        requireElement(root(), 'rm-skills-panel h2', HTMLElement),
      );
    });

    it('shows "Deleting…" while in flight', async () => {
      await open([confirmedGroup], grouped);
      await click(named('Delete alias group .NET'));
      api.deleteAliasGroup.mockReturnValue(new Subject());

      await click(deleteDialogButton('Delete'));

      expect(root().querySelector('rm-confirm-dialog footer')?.textContent).toContain('Deleting…');
    });

    it('keeps the dialog open with an error in an alert when the delete fails', async () => {
      await open([confirmedGroup], grouped);
      await click(named('Delete alias group .NET'));
      api.deleteAliasGroup.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));

      await click(deleteDialogButton('Delete'));

      expect(text(requireElement(root(), 'rm-confirm-dialog [role="alert"]', HTMLElement))).toBe(
        'Error: Could not delete the alias group .NET. Try again.',
      );
      expect(requireElement(root(), 'rm-confirm-dialog dialog', HTMLDialogElement).open).toBe(true);
    });

    it('closes, reloads and says it was already deleted on a 404', async () => {
      await open([confirmedGroup], grouped);
      await click(named('Delete alias group .NET'));
      api.deleteAliasGroup.mockReturnValue(throwError(() => problem(404)));
      api.listAliasGroups.mockReturnValue(of([]));
      api.getPoolSkills.mockReturnValue(of({ skills: priyaOnly }));

      await click(deleteDialogButton('Delete'));

      expect(status()).toBe('The alias group .NET was already deleted.');
      expect(requireElement(root(), 'rm-confirm-dialog dialog', HTMLDialogElement).open).toBe(
        false,
      );
    });
  });

  describe('keeping the UI free of rules', () => {
    it('shows no alias limit anywhere', async () => {
      await open([dotNet]);
      await click(labelled('Create alias group'));

      expect(root().textContent).not.toMatch(/\b20\b/);
    });
  });
});
