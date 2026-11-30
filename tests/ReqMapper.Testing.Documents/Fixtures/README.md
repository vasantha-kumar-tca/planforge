# Committed fixtures

Two small PDFs, one page each, made once with `pypdf` 5.1 (`PdfWriter.encrypt`, AES-128) from a
hand-written one-page PDF whose text is "This sentence is the readable content of the fixture page.":

- `encrypted-user-password.pdf`: user password `user-secret`, so it cannot be opened without one.
- `owner-password-only.pdf`: empty user password, owner password `owner-secret`. It opens without a
  password, as PDFs that only restrict printing or copying do.

Everything else the tests need (text and image-only PDFs, Word and PowerPoint files, ZIPs) is built
in memory by the classes in this project.
