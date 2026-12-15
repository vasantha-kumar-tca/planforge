import { TestBed } from '@angular/core/testing';
import { FileDownload } from './file-download';

describe('FileDownload', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('clicks a temporary download link named after the file, then cleans up', () => {
    const create = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:deck');
    const revoke = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);
    const clicked: { download: string; href: string }[] = [];
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (
      this: HTMLAnchorElement,
    ) {
      clicked.push({ download: this.download, href: this.getAttribute('href') ?? '' });
      expect(document.body.contains(this)).toBe(true);
    });
    const blob = new Blob(['x']);

    TestBed.inject(FileDownload).save(blob, 'plan-v1.pptx');

    expect(create).toHaveBeenCalledWith(blob);
    expect(clicked).toEqual([{ download: 'plan-v1.pptx', href: 'blob:deck' }]);
    expect(revoke).toHaveBeenCalledWith('blob:deck');
    expect(document.querySelector('a[download]')).toBeNull();
  });

  it('cleans up even when the click throws', () => {
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:deck');
    const revoke = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {
      throw new Error('blocked');
    });

    expect(() => {
      TestBed.inject(FileDownload).save(new Blob(['x']), 'plan-v1.pptx');
    }).toThrow('blocked');

    expect(revoke).toHaveBeenCalledWith('blob:deck');
    expect(document.querySelector('a[download]')).toBeNull();
  });
});
