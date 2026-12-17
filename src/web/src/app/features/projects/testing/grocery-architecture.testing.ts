import {
  type ArchitectureView,
  type DiagramNode,
  type DiagramRelationship,
  type TechChoice,
} from '../models/planning.model';
import { techChoice } from './planning.testing';
import { type DiagramPart } from '../components/architecture-diagram/architecture-scene.model';

/** The diagram of the grocery-ordering demo: ten containers, two people, two external systems, 14 arrows. */
/** Where a node sits: its band and its order inside the band. */
interface Placement<TBand extends DiagramNode['band']> {
  readonly band: TBand;
  readonly order: number;
}

function container(
  id: string,
  layer: string,
  containerKind: string,
  { band, order }: Placement<'Front' | 'Services' | 'Data'>,
): DiagramNode {
  return {
    id,
    type: 'Container',
    name: layer,
    description: `Responsibility of ${layer}`,
    band,
    order,
    layer,
    containerKind,
    evidence: [],
  };
}

function actor(
  id: string,
  type: 'Person' | 'ExternalSystem',
  name: string,
  { band, order }: Placement<'People' | 'External'>,
): DiagramNode {
  return {
    id,
    type,
    name,
    description: `${name} takes part`,
    band,
    order,
    layer: null,
    containerKind: null,
    evidence: [],
  };
}

function arrow(step: number, fromId: string, toId: string, label: string): DiagramRelationship {
  return { fromId, toId, label, step };
}

export const groceryNodes: readonly DiagramNode[] = [
  actor('P1', 'Person', 'Customer', { band: 'People', order: 0 }),
  actor('P2', 'Person', 'Store manager', { band: 'People', order: 1 }),
  container('C1', 'Frontend', 'WebApp', { band: 'Front', order: 0 }),
  container('C2', 'Mobile app', 'MobileApp', { band: 'Front', order: 1 }),
  container('C3', 'Backend API', 'Api', { band: 'Services', order: 0 }),
  container('C4', 'Notifications', 'Service', { band: 'Services', order: 1 }),
  container('C5', 'Background worker', 'Service', { band: 'Services', order: 2 }),
  container('C6', 'Identity', 'Identity', { band: 'Services', order: 3 }),
  container('C7', 'Messaging', 'Queue', { band: 'Services', order: 4 }),
  container('C8', 'Database', 'Database', { band: 'Data', order: 0 }),
  container('C9', 'Cache', 'Cache', { band: 'Data', order: 1 }),
  container('C10', 'File storage', 'FileStorage', { band: 'Data', order: 2 }),
  actor('X1', 'ExternalSystem', 'Payment gateway', { band: 'External', order: 0 }),
  actor('X2', 'ExternalSystem', 'Email provider', { band: 'External', order: 1 }),
];

export const groceryRelationships: readonly DiagramRelationship[] = [
  arrow(1, 'P1', 'C1', 'Places orders'),
  arrow(2, 'P2', 'C1', 'Manages stock levels'),
  arrow(3, 'P1', 'C2', 'Reorders on the go'),
  arrow(4, 'C1', 'C6', 'Signs users in'),
  arrow(5, 'C1', 'C3', 'Sends orders (JSON/HTTPS)'),
  arrow(6, 'C2', 'C3', 'Calls (JSON/HTTPS)'),
  arrow(7, 'C3', 'C8', 'Reads and writes'),
  arrow(8, 'C3', 'C9', 'Caches product pages'),
  arrow(9, 'C3', 'C7', 'Publishes events'),
  arrow(10, 'C3', 'X1', 'Charges cards'),
  arrow(11, 'C7', 'C4', 'Delivers events'),
  arrow(12, 'C7', 'C5', 'Delivers events'),
  arrow(13, 'C4', 'X2', 'Sends emails'),
  arrow(14, 'C5', 'C10', 'Stores invoices'),
];

export const groceryArchitecture: ArchitectureView = {
  legacy: false,
  nodes: groceryNodes,
  relationships: groceryRelationships,
};

const TECHNOLOGY_OF_LAYER: Readonly<Record<string, string>> = {
  Frontend: 'Angular',
  'Mobile app': 'Ionic with Angular',
  'Backend API': 'ASP.NET Core',
  Notifications: 'Azure Functions',
  'Background worker': '.NET Worker Service',
  Identity: 'Microsoft Entra ID',
  Messaging: 'RabbitMQ',
  Database: 'PostgreSQL',
  Cache: 'Redis',
  'File storage': 'Azure Blob Storage',
};

const GAP_LAYERS: readonly string[] = ['Notifications', 'File storage'];

/** The parts the diagram draws: nodes joined with their technology and gap flag. */
export const groceryParts: readonly DiagramPart[] = groceryNodes.map((node) => ({
  node,
  technology: node.layer === null ? null : (TECHNOLOGY_OF_LAYER[node.layer] ?? null),
  hasGap: node.layer !== null && GAP_LAYERS.includes(node.layer),
}));

/** The choices behind the containers: preferred, with a potential gap where the parts have one. */
export const groceryChoices: readonly TechChoice[] = groceryNodes.flatMap((node) =>
  node.layer === null
    ? []
    : [
        techChoice({
          layer: node.layer,
          technology: TECHNOLOGY_OF_LAYER[node.layer] ?? node.layer,
          origin: 'Preferred',
          potentialGap: GAP_LAYERS.includes(node.layer),
        }),
      ],
);
