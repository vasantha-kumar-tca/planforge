// jsdom does not implement the modal methods of <dialog>. This minimal stand-in reflects the
// `open` attribute and fires `close`, which is all the dialog component's specs rely on.
// Real browsers use their own implementation (focus trap, inert page, backdrop).
const dialogPrototype = HTMLDialogElement.prototype;

if (typeof dialogPrototype.showModal !== 'function') {
  dialogPrototype.showModal = function showModal(this: HTMLDialogElement): void {
    this.setAttribute('open', '');
  };
  dialogPrototype.close = function close(this: HTMLDialogElement): void {
    this.removeAttribute('open');
    this.dispatchEvent(new Event('close'));
  };
}
