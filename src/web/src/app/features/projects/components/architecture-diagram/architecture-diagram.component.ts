import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
  resource,
} from '@angular/core';
import { Disclosure } from '../../../../shared/ui/disclosure/disclosure';
import { originText } from '../../../../shared/ui/origin-tag/origin-tag';
import {
  type ArchitectureView,
  type ChoiceSwap,
  type DiagramNode,
  type TechChoice,
} from '../../models/planning.model';
import {
  type ContextItem,
  type FlowLine,
} from '../architecture-flow-list/architecture-flow-list.model';
import { ArchitectureFlowListComponent } from '../architecture-flow-list/architecture-flow-list.component';
import { DiagramIconComponent } from '../tech-logo/diagram-icon.component';
import { TechLogoComponent } from '../tech-logo/tech-logo.component';
import { type DiagramPart, type Scene, type SceneTile } from './architecture-scene.model';
import { ARCHITECTURE_LAYOUT } from './architecture-layout.token';

/** The button around a tile and its caption. */
function boxOf(tile: SceneTile): TileView['box'] {
  return {
    left: tile.label.x,
    top: tile.tile.y,
    height: tile.label.y + tile.label.height - tile.tile.y,
  };
}

/**
 * The name of a container button. Its visible text is the name, the technology and, with a gap, the
 * "Gap" pill, so the name starts with those words in that order (WCAG 2.5.3), then adds the origin.
 */
function accessibleNameOf(
  name: string,
  technology: string,
  originWord: string,
  state: { readonly isSwapped: boolean; readonly hasGap: boolean },
): string {
  if (state.isSwapped) {
    return `${name}, ${technology}, ${originWord}, swap pending`;
  }
  return state.hasGap
    ? `${name}, ${technology}, Gap, ${originWord}`
    : `${name}, ${technology}, ${originWord}`;
}

/** What a tile shows: the scene's place joined with the node, its choice and its pending swap. */
interface TileView {
  readonly tile: SceneTile;
  readonly part: DiagramPart;
  readonly kindIcon: string;
  /** The origin icon name and word of a container; null for a person or an external system. */
  readonly origin: { readonly icon: string; readonly word: string } | null;
  readonly caption: string;
  readonly accessibleName: string;
  readonly layer: string | null;
  readonly highlighted: boolean;
  /** The size of the whole button: the tile and its caption. */
  readonly box: { readonly left: number; readonly top: number; readonly height: number };
}

const LEGACY_NOTE = 'Made before diagrams: people and connections are not shown.';
const LOADING_TEXT = 'Drawing the diagram…';
const ERROR_TEXT =
  'The diagram could not be drawn. The flow list and the table below hold the same information.';
const PERSON_CAPTION = 'Person';
const EXTERNAL_CAPTION = 'External system';
const YOUR_CHOICE = 'Your choice';
const NO_SCENE_SIZE = 0;

/** The origins the Key explains, in the order of the table. */
const KEY_ORIGINS: readonly { readonly icon: string; readonly word: string }[] = [
  { icon: 'Mandated', word: 'Mandated' },
  { icon: 'Preferred', word: 'Preferred' },
  { icon: 'PoolAligned', word: 'Pool-aligned' },
  { icon: 'Recommended', word: 'Recommended' },
  { icon: 'YourChoice', word: YOUR_CHOICE },
];

/**
 * The proposed solution as an architecture diagram in the style of a cloud reference
 * architecture: a logo tile per container inside three tier boxes, people on the left, external
 * systems on the right, and numbered arrows explained in the flow list under it. ELK places
 * everything (ADR 0069); this component draws what the scene says. Technology, origin, gap and
 * pending swaps are joined from `choices` and `swaps` by layer, so a swap made through the advisor
 * redraws at once. It decides nothing: a tile only says which layer was activated.
 */
@Component({
  selector: 'rm-architecture-diagram',
  imports: [ArchitectureFlowListComponent, DiagramIconComponent, Disclosure, TechLogoComponent],
  templateUrl: './architecture-diagram.component.html',
  styleUrl: './architecture-diagram.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ArchitectureDiagramComponent {
  readonly view = input.required<ArchitectureView>();
  readonly choices = input.required<readonly TechChoice[]>();
  readonly swaps = input<readonly ChoiceSwap[]>([]);
  /** The layer whose row was picked from the diagram. */
  readonly highlightedLayer = input<string | null>(null);
  readonly containerActivated = output<string>();

  protected readonly legacyNote = LEGACY_NOTE;
  protected readonly loadingText = LOADING_TEXT;
  protected readonly errorText = ERROR_TEXT;
  protected readonly keyOrigins = KEY_ORIGINS;

  /**
   * The parts of the diagram. A container whose layer is not in `choices` is not drawn; tooling
   * (Delivery band) is listed beside the diagram, so `layoutArchitecture` leaves it out.
   */
  private readonly parts = computed<DiagramPart[]>(() => {
    const choiceByLayer = new Map(this.choices().map((choice) => [choice.layer, choice] as const));
    const swapByLayer = new Map(this.swaps().map((swap) => [swap.layer, swap] as const));
    return this.view().nodes.flatMap((node): DiagramPart[] => {
      if (node.type !== 'Container') {
        return [{ node, technology: null, hasGap: false }];
      }
      const choice = node.layer === null ? undefined : choiceByLayer.get(node.layer);
      if (choice === undefined) {
        return [];
      }
      const swap = swapByLayer.get(choice.layer);
      return [
        {
          node,
          technology: swap?.technology ?? choice.technology,
          hasGap: swap === undefined && choice.potentialGap,
        },
      ];
    });
  });

  private readonly placeDiagram = inject(ARCHITECTURE_LAYOUT);

  private readonly layout = resource({
    params: () => ({ parts: this.parts(), relationships: this.view().relationships }),
    loader: ({ params }) => this.placeDiagram(params.parts, params.relationships),
  });

  protected readonly scene = computed<Scene | null>(() =>
    this.layout.hasValue() ? this.layout.value() : null,
  );
  protected readonly failed = computed(() => this.layout.status() === 'error');

  protected readonly tiles = computed<TileView[]>(() => {
    const scene = this.scene();
    if (scene === null) {
      return [];
    }
    const partById = new Map(this.parts().map((part) => [part.node.id, part] as const));
    const choiceByLayer = new Map(this.choices().map((choice) => [choice.layer, choice] as const));
    const swapLayers = new Set(this.swaps().map((swap) => swap.layer));
    return scene.tiles.flatMap((tile) => {
      const part = partById.get(tile.id);
      return part === undefined ? [] : [this.tileViewOf(tile, part, choiceByLayer, swapLayers)];
    });
  });

  protected readonly people = computed(() => this.itemsOf('Person'));
  protected readonly externalSystems = computed(() => this.itemsOf('ExternalSystem'));

  protected readonly steps = computed<FlowLine[]>(() => {
    const names = new Map(this.parts().map((part) => [part.node.id, part.node.name] as const));
    return [...this.view().relationships]
      .sort((left, right) => left.step - right.step)
      .flatMap((arrow) => {
        const from = names.get(arrow.fromId);
        const to = names.get(arrow.toId);
        return from === undefined || to === undefined
          ? []
          : [{ step: arrow.step, from, to, label: arrow.label }];
      });
  });

  protected readonly summary = computed(() => {
    const containers = this.parts().filter(
      (part) => part.node.type === 'Container' && part.node.band !== 'Delivery',
    ).length;
    return (
      `${String(containers)} containers, ${String(this.people().length)} people, ` +
      `${String(this.externalSystems().length)} external systems, ` +
      `${String(this.steps().length)} connections. The connections are listed below in step order.`
    );
  });

  /** The one line shown while the section is collapsed. */
  protected readonly hint = computed(() => {
    const containers = this.parts().filter(
      (part) => part.node.type === 'Container' && part.node.band !== 'Delivery',
    ).length;
    return `${String(containers)} containers, ${String(this.steps().length)} connections`;
  });

  protected readonly announcement = computed(() => {
    const layer = this.highlightedLayer();
    const tile = this.tiles().find((candidate) => candidate.layer === layer && layer !== null);
    return tile === undefined
      ? ''
      : `Selected ${tile.part.node.name}: ${tile.part.technology ?? ''}`;
  });

  protected readonly canvasWidth = computed(() => this.scene()?.width ?? NO_SCENE_SIZE);
  protected readonly canvasHeight = computed(() => this.scene()?.height ?? NO_SCENE_SIZE);

  protected activate(item: TileView): void {
    if (item.layer !== null) {
      this.containerActivated.emit(item.layer);
    }
  }

  private tileViewOf(
    tile: SceneTile,
    part: DiagramPart,
    choiceByLayer: ReadonlyMap<string, TechChoice>,
    swapLayers: ReadonlySet<string>,
  ): TileView {
    const layer = part.node.layer;
    return part.node.type === 'Container'
      ? this.containerTileView(
          tile,
          part,
          layer === null ? undefined : choiceByLayer.get(layer),
          layer !== null && swapLayers.has(layer),
        )
      : this.actorTileView(tile, part);
  }

  private actorTileView(tile: SceneTile, part: DiagramPart): TileView {
    const isPerson = part.node.type === 'Person';
    return {
      tile,
      part,
      kindIcon: isPerson ? 'Person' : 'External',
      origin: null,
      caption: isPerson ? PERSON_CAPTION : EXTERNAL_CAPTION,
      accessibleName: part.node.name,
      layer: null,
      highlighted: false,
      box: boxOf(tile),
    };
  }

  private containerTileView(
    tile: SceneTile,
    part: DiagramPart,
    choice: TechChoice | undefined,
    isSwapped: boolean,
  ): TileView {
    const node = part.node;
    const origin =
      isSwapped || choice === undefined
        ? { icon: 'YourChoice', word: YOUR_CHOICE }
        : { icon: choice.origin, word: originText(choice.origin) };
    const technology = part.technology ?? '';
    return {
      tile,
      part,
      kindIcon: node.containerKind ?? 'Box',
      origin,
      caption: technology,
      accessibleName: accessibleNameOf(node.name, technology, origin.word, {
        isSwapped,
        hasGap: part.hasGap,
      }),
      layer: node.layer,
      highlighted: node.layer !== null && node.layer === this.highlightedLayer(),
      box: boxOf(tile),
    };
  }

  private itemsOf(type: DiagramNode['type']): ContextItem[] {
    return this.parts()
      .filter((part) => part.node.type === type)
      .map(({ node }) => ({
        id: node.id,
        name: node.name,
        description: node.description,
        evidence: node.evidence,
      }));
  }
}
