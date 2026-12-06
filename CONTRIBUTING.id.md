# Berkontribusi ke Chickxel

[English](CONTRIBUTING.md) · [한국어](CONTRIBUTING.ko.md) · [日本語](CONTRIBUTING.ja.md) · [简体中文](CONTRIBUTING.zh-Hans.md) · [繁體中文](CONTRIBUTING.zh-Hant.md) · [Español](CONTRIBUTING.es.md) · [Português (Brasil)](CONTRIBUTING.pt-BR.md) · [Deutsch](CONTRIBUTING.de.md) · [Français](CONTRIBUTING.fr.md) · [Русский](CONTRIBUTING.ru.md) · [Türkçe](CONTRIBUTING.tr.md) · [Bahasa Indonesia](CONTRIBUTING.id.md) · [Tiếng Việt](CONTRIBUTING.vi.md) · [ไทย](CONTRIBUTING.th.md)

Dokumen ini adalah terjemahan dari CONTRIBUTING.md (naskah asli bahasa Inggris).

Perbaikan bug, terjemahan, perbaikan dokumentasi, dan fitur baru diterima sebagai pull request.

## Sebelum memulai

| Yang Anda punya | Ke mana mengirimnya |
|---|---|
| Bug, hal yang mengganggu, atau ide | [Discord](https://discord.gg/Avw7aUVxqr) atau [Issues](https://github.com/1000Pro-1997/Chickxel/issues) (sertakan versi dari **Bantuan > Tentang Chickxel…** dan OS Anda) |
| Perubahan kecil: salah ketik, terjemahan, perbaikan bug yang jelas | Langsung pull request |
| Fitur baru atau perubahan UI | Issue atau pesan Discord dulu, agar pendekatannya disepakati sebelum Anda menghabiskan waktu |
| Aset (efek, palet, kuas, dan sebagainya) | Bukan pull request: unggah dari aplikasi dengan **Terbitkan Online** |

## Cara pull request ditangani

1. Fork repositori, buat branch, lalu buka pull request ke `main`.
2. CI membangun aplikasi dan menjalankan pengujian di Windows, macOS, dan Linux. Untuk kontributor pertama kali, CI berjalan setelah pengelola menyetujuinya.
3. Pengelola meninjau setiap perubahan. Hanya pengelola yang dapat menggabungkan, dan mungkin meminta perubahan terlebih dahulu.
4. Pull request digabungkan dengan squash merge menjadi satu commit.
5. Pengelola menulis catatan perubahan dan catatan rilis. Jangan mengedit berkas `CHANGELOG*.md`.

## Build dan pengujian

- Anda memerlukan .NET 10 SDK.
- Sebelum mengirim, kedua perintah ini harus berhasil:

  ```
  dotnet build Chickxel.sln
  dotnet test Chickxel.sln
  ```

- Situs web dibuat dari `docs/i18n/`. Jika Anda mengubah berkas di sana, jalankan `python tools/build-docs.py` dan commit juga berkas yang dihasilkan. Jangan mengedit HTML hasil di `docs/` secara manual; CI gagal jika berbeda dari sumbernya.
- Selengkapnya tentang struktur proyek: [DEVELOPMENT.md](DEVELOPMENT.md) (bahasa Korea).

## Aturan perubahan

- **Jangan gunakan emoji atau karakter simbol sebagai ikon.** Tombol, menu, tab, dan daftar memakai ikon vektor. Tambahkan ikon garis 24×24 (gaya Lucide) ke `src/Chickxel.App/VectorIcons.cs` dan tampilkan dengan `Ui.Icon`, `Ui.IconButton`, atau `MenuItem.Icon`. Ikon Lucide baru juga dicatat di `THIRD-PARTY-NOTICES.md`.
- **Jangan gunakan emoji di dokumen atau pesan commit** juga.
- **Kelompokkan pengaturan dalam kotak grup.** Jika jendela atau panel menampilkan beberapa pengaturan, masukkan yang saling terkait ke `Ui.Group(judul, isi)`, bukan satu kolom panjang.
- **Input lebar × tinggi memakai `SizeField`** (`src/Chickxel.App/SizeField.cs`), bukan dua kotak angka terpisah.
- **Enter tidak mengonfirmasi jendela baru.** Di dialog dan jendela pengaturan, tindakan hanya terjadi saat tombol diklik, dan Esc membatalkan.
- **Jangan menulis teks UI langsung di kode.** Masukkan teks baru ke `src/Chickxel.App/Localization/UiStrings.resx` (Korea) dan `UiStrings.en.resx` (Inggris). Bahasa lain bersifat opsional; terjemahan kosong ditampilkan dalam bahasa Inggris.
- **Path lintas platform.** Susun path dengan `Path.Combine`, dan jangan menambahkan nama berkas yang hanya berbeda huruf besar-kecilnya.
- **Jangan mengubah akhir baris** secara manual; `.gitattributes` yang mengaturnya.
- **Isi panduan penggunaan** (`docs/i18n/guide*`, `src/Chickxel.App/Assets/Help/`): jangan menulis ulang di pull request Anda. Jelaskan di pull request apa yang seharusnya tertulis di panduan, dan pengelola akan memperbaruinya. Perbaikan terjemahan diterima.

Aturan lengkap, ditulis untuk manusia dan agen AI, ada di [AGENTS.md](AGENTS.md) (bahasa Korea).

## Terjemahan

- Teks aplikasi untuk bahasa selain Korea dan Inggris ada di `src/Chickxel.App/Localization/Languages/<kode>.csv`. Setiap baris berisi `kunci, terjemahan, naskah asli bahasa Inggris`. Ubah hanya kolom terjemahan.
- Pertahankan placeholder seperti `{0}` dan `{name}`; `{0}` dan `{1}` boleh dipindah sesuai urutan kata. Pengujian memeriksa bahwa setiap terjemahan memiliki placeholder yang sama.
- Teks situs web dan panduan ada di `docs/i18n/**/*.csv`, satu kolom per bahasa. Jalankan `python tools/build-docs.py` setelah mengubahnya.
- Ingin menambahkan bahasa baru? Tanyakan dulu di issue atau di Discord.

## Lisensi

Kode sumber Chickxel tersedia untuk dilihat (source-available), tetapi bukan sumber terbuka. Lihat [LICENSE](LICENSE).

Dengan mengirim pull request, patch, atau terjemahan, Anda menyetujui bagian 5 lisensi: Anda menegaskan berhak menyumbangkannya, dan memberi pemegang hak cipta lisensi yang berlaku selamanya, di seluruh dunia, non-eksklusif, bebas royalti, dan tidak dapat dicabut untuk menggunakan, mengubah, mendistribusikan, mensublisensikan, dan melisensikan ulang kontribusi tersebut sebagai bagian dari Chickxel atau dengan cara lain. Aset yang diunggah dengan **Terbitkan Online** tidak termasuk; setiap paket aset tetap memakai lisensinya sendiri.

Jika terjemahan ini berbeda dari naskah asli bahasa Inggris, yang berlaku adalah naskah asli bahasa Inggris.
