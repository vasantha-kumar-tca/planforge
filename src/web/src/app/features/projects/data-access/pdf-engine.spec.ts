import { TestBed } from '@angular/core/testing';
import { PDF_JS_LOADER, PDF_WORKER_PATH, PdfEngine, type PdfJsModule } from './pdf-engine';

interface Fake {
  readonly module: PdfJsModule;
  readonly sources: { data: Uint8Array; isEvalSupported: boolean }[];
  readonly destroyed: { count: number };
}

function fakeModule(opens: Promise<unknown>): Fake {
  const sources: Fake['sources'] = [];
  const destroyed = { count: 0 };
  const module = {
    version: '9.9.9',
    GlobalWorkerOptions: { workerSrc: '' },
    getDocument: (source: { data: Uint8Array; isEvalSupported: boolean }) => {
      sources.push(source);
      return {
        promise: opens.then(() => ({
          numPages: 3,
          getPage: () => Promise.reject(new Error('no')),
        })),
        destroy: () => {
          destroyed.count += 1;
          return Promise.resolve();
        },
      };
    },
    TextLayer: class {
      render(): Promise<void> {
        return Promise.resolve();
      }
    },
  } as unknown as PdfJsModule;
  return { module, sources, destroyed };
}

describe('PdfEngine', () => {
  function engineWith(fake: Fake): PdfEngine {
    TestBed.configureTestingModule({
      providers: [{ provide: PDF_JS_LOADER, useValue: () => Promise.resolve(fake.module) }],
    });
    return TestBed.inject(PdfEngine);
  }

  it('opens the bytes with eval switched off, because the file is untrusted', async () => {
    const fake = fakeModule(Promise.resolve());
    const engine = engineWith(fake);

    const pdf = await engine.open(new Uint8Array([1, 2, 3]).buffer);

    expect(pdf.pageCount).toBe(3);
    expect(fake.sources).toHaveLength(1);
    expect(fake.sources[0]?.isEvalSupported).toBe(false);
    expect(Array.from(fake.sources[0]?.data ?? [])).toEqual([1, 2, 3]);
  });

  it('points pdf.js at the worker file the build copies, keyed to the pdf.js version', async () => {
    const fake = fakeModule(Promise.resolve());
    const engine = engineWith(fake);

    await engine.open(new ArrayBuffer(1));

    expect(fake.module.GlobalWorkerOptions.workerSrc).toMatch(
      new RegExp(`${PDF_WORKER_PATH.replaceAll('.', '\\.')}\\?v=9\\.9\\.9$`),
    );
  });

  it('rejects when the file is not a readable PDF', async () => {
    const engine = engineWith(fakeModule(Promise.reject(new Error('Invalid PDF structure'))));

    await expect(engine.open(new ArrayBuffer(1))).rejects.toThrow('Invalid PDF structure');
  });

  it('frees the worker copy when the document is destroyed', async () => {
    const fake = fakeModule(Promise.resolve());
    const pdf = await engineWith(fake).open(new ArrayBuffer(1));

    await pdf.destroy();

    expect(fake.destroyed.count).toBe(1);
  });
});
