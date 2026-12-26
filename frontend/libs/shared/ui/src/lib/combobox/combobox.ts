import { ListKeyManager, type ListKeyManagerOption } from '@angular/cdk/a11y';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  model,
  output,
  signal,
  viewChild,
  viewChildren,
} from '@angular/core';

import { FormField } from '../form-field/form-field';
import type { SelectOption } from '../select/select-option';

let uniqueId = 0;

// An accessible search combobox (WAI-ARIA list autocomplete): a text input over a popup listbox of
// matching options. The caller owns the search — `searched` emits the typed query (debounce/fetch
// upstream) and the caller feeds the resulting `options` back, with `loading` set meanwhile; picking one
// emits `selected` and fills the input with its label. With `hasMore` set, `moreRequested` asks for further
// options when the list is scrolled near its end; `resultsText` announces what is listed. `text` presets or clears the input without
// starting a search. Keyboard: the arrow keys, Home and End move the active option, Enter selects it,
// Escape closes the list.
@Component({
  selector: 'roomy-combobox',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormField],
  templateUrl: './combobox.html',
  styleUrl: './combobox.css',
})
export class Combobox {
  readonly label = input.required<string>();
  readonly placeholder = input.required<string>();
  readonly options = input.required<readonly SelectOption[]>();
  readonly noResultsText = input.required<string>();
  readonly searchingText = input.required<string>();
  readonly resultsText = input('');
  readonly loading = input(false);
  readonly hasMore = input(false);
  readonly text = model('');
  readonly searched = output<string>();
  readonly selected = output<string>();
  readonly moreRequested = output<void>();

  private readonly id = `roomy-combobox-${uniqueId++}`;
  protected readonly listboxId = `${this.id}-listbox`;

  private readonly injector = inject(Injector);
  private readonly listbox = viewChild<ElementRef<HTMLElement>>('listbox');
  private readonly optionElements = viewChildren<string, ElementRef<HTMLElement>>('optionElement', {
    read: ElementRef,
  });
  private readonly listKeys = new ListKeyManager<SelectOption & ListKeyManagerOption>(
    this.options,
    this.injector,
  )
    .withHomeAndEnd()
    .withWrap();

  protected readonly open = signal(false);

  protected readonly listboxOpen = computed(() => this.open() && this.options().length > 0);
  protected readonly statusText = computed(() => {
    if (!this.open()) return '';
    if (this.loading()) return this.searchingText();
    if (this.options().length > 0) return this.resultsText();
    return this.text().length > 0 ? this.noResultsText() : '';
  });
  protected readonly activeIndex = computed(() => {
    const active = this.listKeys.activeItem;
    return active === null
      ? -1
      : this.options().findIndex((option) => option.value === active.value);
  });
  protected readonly activeDescendant = computed(() =>
    this.listboxOpen() && this.activeIndex() >= 0 ? this.optionId(this.activeIndex()) : null,
  );

  protected optionId(index: number): string {
    return `${this.id}-option-${index}`;
  }

  protected onInput(value: string): void {
    this.text.set(value);
    this.activate(-1);
    this.open.set(true);
    const listbox = this.listbox()?.nativeElement;
    if (listbox) listbox.scrollTop = 0;
    this.searched.emit(value);
  }

  protected onScroll(listbox: HTMLElement): void {
    const remaining = listbox.scrollHeight - listbox.scrollTop - listbox.clientHeight;
    const nearEnd = remaining <= listbox.clientHeight;
    if (nearEnd && this.hasMore() && !this.loading()) this.moreRequested.emit();
  }

  protected onFocus(): void {
    this.open.set(true);
  }

  protected close(): void {
    this.open.set(false);
    this.activate(-1);
  }

  protected onKeydown(event: KeyboardEvent): void {
    switch (event.key) {
      case 'ArrowDown':
      case 'ArrowUp':
        this.open.set(true);
        this.moveActive(event);
        break;
      case 'Home':
      case 'End':
        if (this.listboxOpen()) this.moveActive(event);
        break;
      case 'Enter': {
        const option = this.options()[this.activeIndex()];
        if (this.listboxOpen() && option) {
          event.preventDefault();
          this.choose(option);
        }
        break;
      }
      case 'Escape':
        this.close();
        break;
    }
  }

  protected activate(index: number): void {
    this.listKeys.updateActiveItem(index);
  }

  protected choose(option: SelectOption, event?: Event): void {
    event?.preventDefault();
    this.text.set(option.label);
    this.close();
    this.selected.emit(option.value);
  }

  private moveActive(event: KeyboardEvent): void {
    this.activate(this.activeIndex());
    this.listKeys.onKeydown(event);
    afterNextRender(
      {
        read: () =>
          this.optionElements()[this.activeIndex()]?.nativeElement.scrollIntoView({
            block: 'nearest',
          }),
      },
      { injector: this.injector },
    );
  }
}
