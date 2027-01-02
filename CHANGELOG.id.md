# Perubahan

File ini adalah terjemahan dari CHANGELOG.md (teks asli berbahasa Inggris) yang menggunakan judul versi yang sama.

## v1.14.182 (2027-01-02)

### Petunjuk ukuran kanvas dan transformasi langsung di kanvas
- Saat Anda mengubah ukuran kanvas atau mentransformasi, petunjuk tampil di kiri bawah kanvas: menyeret handle ikut meregangkan gambar, sedangkan menyeret dengan tombol kanan hanya mengubah ukuran.
- Saat ada piksel yang dipilih, pintasan ubah ukuran dan putar tampil di tempat yang sama: Ctrl+T untuk seleksi dan Alt+Shift+C untuk seleksi di semua frame. Pintasan yang Anda ubah ditampilkan sesuai pengaturan.

### Cara baru membuka ukuran kanvas
- Ada tombol baru **Ukuran kanvas** dan **Transformasi seluruh layer** di bagian bawah bilah alat kiri. Tombol ini hanya tampil bila jendela cukup tinggi.
- **Ukuran kanvas…** juga bisa dipilih dari menu klik kanan gambar pratinjau dan tab dokumen.

### Alat Wilayah kini bernama Hitbox
- Nama alat, jendela, dan menunya kini **Hitbox**. Cara pakai, pintasan Anda, dan file tersimpan tetap sama.
- Panduan pengguna juga memakai nama baru, dengan gambar baru berupa frame serangan.

## v1.14.181 (2027-01-02)

### Pasang tulang dan gerakkan dengan meminta AI
- Minta di obrolan AI, misalnya "Pasang tulang pada karakter ini dan buat animasi berjalan dan berlari", lalu AI memasang tulang pada satu gambar tampak samping dan membuat animasi diam, berjalan, dan berlari sebagai dokumen baru. Gambar aslinya tidak berubah.
- Sebelum membuat animasi, AI dapat melihat tulang dan frame sebagai gambar, lalu memperbaiki bagian yang salah terbagi dan sendi yang meleset.
- Fitur ini masih disempurnakan, jadi namanya kini diberi label beta: **Edit > Pasang Tulang dan Gerakkan (beta)…**

## v1.14.180 (2027-01-02)

### Pasang tulang pada satu gambar tampak samping lalu buat jalan dan lari
- **Edit > Pasang Tulang dan Gerakkan…** menemukan badan, ekor, lengan, kaki, dan tulang dalam satu gambar tampak samping, lalu membuat gerakan yang dipilih (Diam, Jalan, atau Lari) sebagai dokumen baru. Jika **Buat ketiganya** aktif, ketiganya dibuat berurutan dalam satu dokumen dengan tag `idle`, `walk`, dan `run`, siap dicoba di Uji gerakan.
- Ia mengenali sendiri apakah karakter berkaki empat atau dua dan ke mana ia menghadap, lalu menyalin kaki dekat yang digelapkan jika kaki jauh tidak digambar. Seret sendi atau cat bagian untuk memperbaiki hasilnya.
- Ia memindahkan piksel asli tanpa membuat warna baru, dan kaki yang menapak tidak tergelincir. Hasil pemeriksaan menunjukkan tergelincir, melayang, dan putus, serta kecepatan menggerakkan karakter di game (px per detik).

![Jalan dan lari dari anak ayam tampak samping](https://1000pro-1997.github.io/Chickxel/assets/changelog/sprite-rig.gif)

### Gerakan bawaan dan sheet per arah saat impor model 3D
- Tombol **Gerakan** di jendela impor memasang gerakan bawaan seperti jalan, lari, dan serangan ke model dengan kerangka humanoid, meski nama tulangnya berbeda. Tanpa model, dimulai dengan manekin.
- **Jumlah arah** (1–16) merender gerakan yang sama dari beberapa arah dengan tag per arah (`walk_down`, `walk_left` …), dan sheet diekspor satu baris per arah. Preset baru **Sheet jalan 8 arah, 64 px**.
- **Di tempat** membuat gerakan yang maju tetap di tempat, dan **Jumlah frame tetap** membagi satu siklus rata ke jumlah frame itu tanpa mengulang frame pertama di akhir.

![Manekin berjalan ke 8 arah](https://1000pro-1997.github.io/Chickxel/assets/changelog/model-directions.gif)

### Panduan menjelaskan fitur baru dan mendaftar efek serta kuas resmi di toko
- Panduan (situs web dan F1) kini menjelaskan Pasang Tulang dan Gerakkan, gerakan 3D bawaan, dan sheet per arah, serta mendaftar efek dan kuas resmi di toko, dengan gambar dan animasi baru.
- Teks panduan menampilkan ikon yang sama dengan tombol aplikasi, dengan warna yang sama, sehingga tombol tanpa tulisan mudah ditemukan.

### Perbaikan dan peningkatan lainnya
- Nama tombol dan menu dirapikan di banyak bahasa.
- Kepala panel AI di Bengkel, Model 3D, dan VFX kini dua baris, sehingga judul tidak lagi bertumpuk dengan pemilih AI dan model.
- Komentar di kode awal skrip baru kini memakai bahasa antarmuka.
- Jendela status AI tidak lagi menyembunyikan baris bawahnya saat ada empat kartu CLI; hanya daftar kartu yang bergulir.
- Petunjuk pemasangan Antigravity tidak lagi mengulang kata sebelum nama akun (di beberapa bahasa).

## v1.14.179 (2027-01-02)

### Google Antigravity di daftar AI (beta)
- Pilih **Antigravity (beta)** di daftar AI untuk menggambar dan mengedit dengan akun Google Anda (gratis, atau paket seperti Google AI Pro atau Ultra). Kunci API tidak diperlukan.
- Fitur ini memakai Antigravity CLI (`agy`) yang terpasang di komputer Anda. Jika belum ada, jendela chat membantu Anda memasangnya dan masuk ke akun.
- Pilih model (Gemini, Claude, dan lainnya yang tersedia di akun Anda) serta upayanya. Cincin di bagian atas menunjukkan seberapa banyak batas paket yang sudah terpakai.
- Yang bisa dipakai hanya alat Chickxel dan, jika Anda minta, pencarian web. AI ini tidak bisa menyentuh file Anda atau menjalankan perintah, dan pengaturan serta riwayat Antigravity Anda sendiri tetap terpisah.

### 20 efek resmi baru di toko
- Toko online punya 20 efek skrip resmi baru: Bintang pusing, Zzz tidur, Emote muncul, Aura penyembuhan, Percikan pukulan, Asap puf kartun, Debu mendarat, Garis kecepatan, Gelembung perisai, Lingkaran sihir, Jiwa keluar, Papan neon, Urutkan piksel, Blur gerak, Palet retro, Siklus siang-malam, Semut berbaris, Jam cooldown, Sulur tumbuh, dan Berendam di air.
- Masing-masing punya pengaturan sendiri (posisi, ukuran, kecepatan, dan warna yang bisa dijadikan gradien), serta nama, deskripsi, dan nama pengaturan dalam semua bahasa aplikasi.
- Efek ini juga bisa dipasang dan dipakai di versi sebelumnya.

![Anak ayam dengan efek resmi dari toko](https://1000pro-1997.github.io/Chickxel/assets/changelog/store-effects.gif)

### Efek skrip dengan tabel angka jadi lebih cepat
- Efek skrip yang menyimpan angka dalam literal array, seperti tabel warna di atas (`const PALETTE = [0x1d2b53, …]`) atau `[x, y, -1]` di dalam `render`, kini berjalan di jalur cepat, bukan di interpreter yang lebih lambat, dengan hasil yang sama.
- Efek seperti Palet retro, Emote muncul, dan Bintang pusing digambar 30 sampai 300 kali lebih cepat.

## v1.14.178 (2027-01-01)

### Seret layer bersarang keluar dari grupnya
- Menyeret layer ke bawah melewati akhir grupnya, atau ke atasnya, kini mengeluarkannya dari grup; terus menyeret mengeluarkannya lebih banyak tingkat.
- Menyeret ke kiri tetap mengeluarkannya satu tingkat, dan kini terus berlanjut selama penunjuk berada di luar blok setiap induk.

![Menyeret layer keluar dari grupnya](https://1000pro-1997.github.io/Chickxel/assets/changelog/layer-drag-out.gif)

### Tombol **Edit gambar** di bawah snapshot obrolan AI
- Snapshot kanvas dan gambar jadi di obrolan AI kini punya tombol **Edit gambar** di samping Sisipkan gambar.
- Tombol ini membuka gambar untuk ditandai: gambar di atasnya atau tambahkan komentar, lalu minta AI mengubah bagian itu (sama seperti mengeklik gambar).

![Mengedit gambar jadi di obrolan AI](https://1000pro-1997.github.io/Chickxel/assets/changelog/chat-edit-image.gif)

### Panduan F1 dalam bahasa Indonesia, Vietnam, dan Thai, serta panduan yang diperbarui
- Panduan F1 dan panduan di situs web kini juga tersedia dalam bahasa Indonesia, Vietnam, dan Thai.
- Halaman baru dan yang diperbarui: bab VFX, region, mode campuran dan kliping, pemulihan, file Aseprite dan PSD, timelapse, warna terindeks, ekspor sekaligus, terminal dan CLI, serta set kuas dan pena bentuk.
- F1 pada alat region dan Pengelola Aset membuka halaman yang tepat.

### Kuas yang diterima muncul di daftar kuas
- Kuas yang diterima dari toko tidak lagi membuat daftar kuas kosong saat selesai dimuat setelah panel dibuka.

## v1.14.177 (2026-12-30)

### Gunakan Chickxel dari terminal dengan perintah `chickxel`
- Setelah Chickxel dibuka sekali, perintah `chickxel` bisa dipakai di terminal baru (PowerShell, cmd, terminal macOS dan Linux), termasuk aplikasi yang diunduh sebagai ZIP.
- Mengetik `chickxel` saja membuka layar terminal: anak ayam dan logo, perintah untuk memulai, tautan ke situs web, Discord, GitHub, dan toko aset, serta kotak input di bawah.
- `/export` dan `/pixelate` menanyakan berkas dan format langkah demi langkah. `/help` menampilkan semua perintah per kelompok, dan `/help call` menampilkan cara pakai lengkap satu perintah.
- Teks mengikuti bahasa yang dipilih di Chickxel.

![Layar awal Chickxel di terminal](https://1000pro-1997.github.io/Chickxel/assets/changelog/terminal-home.png)

### Lihat dan sunting proyek dan VFX tanpa jendela
- `chickxel call <berkas> <alat>` menjalankan salah satu dari 87 alat penyuntingan obrolan AI dan MCP tanpa jendela: menggambar dan mengisi, layer dan frame, efek, tilemap, preset dan emitter VFX. Perubahan disimpan.
- `chickxel batch` menjalankan beberapa alat berurutan dan menyimpan sekali; jika satu gagal, tidak ada yang disimpan. `chickxel view` menggambar gambar, frame, atau pratinjau VFX di terminal dengan blok.
- Agen AI seperti Claude Code atau Codex dapat melihat keadaan saat ini dan menyuntingnya tanpa membuka Chickxel. `chickxel tools` mencantumkan alat dan argumennya, dan `--json` memberi hasil dalam JSON.
- Target berupa proyek .chickxel, gambar seperti PNG (disimpan di sebelahnya sebagai .chickxel), berkas JSON VFX, dan VFX Anda (`vfx:<nama>`, didaftar dengan `chickxel vfx-list`). `chickxel new` membuat proyek kosong.

## v1.14.176 (2026-12-28)

### VFX: buat efek partikel untuk mesin game
- Halaman **VFX** baru di tab Bengkel (tepat setelah Efek) membuat efek game (ledakan, pukulan, tebasan, api, penyembuhan, aura, cuaca …) dari emitor, seperti sistem partikel di Unity dan Godot, dan memutarnya langsung saat Anda mengubah nilai.
- Tiap emitor punya emisi (laju, semburan, jeda), masa hidup, bentuk kemunculan, arah dan kecepatan, gravitasi dan gaya lain, hambatan, noise, rotasi, ukuran dan warna sepanjang masa hidup, gambar partikel (bentuk bawaan, layer saat ini, frame dokumen, atau PNG, dengan animasi frame), pendar aditif, jejak, dan sub-emitor.
- **Ekspor** menulis aset asli mesin game: prefab Unity dengan satu Particle System per emitor, scene Godot 4 dengan node GPUParticles2D, atau sprite sheet yang sudah dipanggang. Mengekspor ulang mempertahankan referensi file.
- 30 efek bawaan (ledakan, percikan pukulan, api, penyembuhan, hujan, salju …) tersedia sebagai VFX yang diterima di daftar VFX, panel VFX tab Animasi, dan Manajer Aset. Mengedit salah satunya menyimpan salinan milik Anda; **Pulihkan VFX bawaan** di Manajer Aset mengembalikan yang dihapus. Ada juga panel AI yang membuat dan menyetel efek sambil melihat pratinjau.
- VFX adalah aset: muncul di Manajer Aset dan bisa dibagikan sebagai file atau diterbitkan ke toko daring.
- Membuka VFX dari Manajer Aset atau tab Animasi membawa Anda ke halaman itu. Melepaskan tab Bengkel ke jendela sendiri ikut membawa halaman VFX, lengkap dengan tombol AI-nya.

![Halaman VFX di tab Bengkel](https://1000pro-1997.github.io/Chickxel/assets/changelog/vfx-page.png)

### Jejak, efek gerakan, dan bayangan sisa
- Emitor **Pita** baru menggambar jalur yang dilalui efek (ayunan pedang, garis lesatan); **Laju per jarak** memancar saat efek bergerak (debu lari, percikan langkah); tekstur **Aktor (bayangan sisa)** membuat bayangan sisa dari objek tempat efek dipasang.
- Pratinjau VFX bisa menggerakkan efek di jalur ayun, lesat, lingkaran, atau jalan untuk memperlihatkan efek ini tanpa menyeret; VFX bawaan Sword Trail, Dash Afterimage, Run Dust, Magic Trail, dan Footstep Sparks terbuka dengan jalurnya.
- Karakter pratinjau kini anak ayam bawaan dari Chickxel Village: ia berjalan dengan kaki bergerak dan menghadap arah geraknya, dan saat mengayun ia memegang senjata di tangan (pedang pendek, pedang panjang, katana, kapak, tombak, atau tongkat sihir) dengan jejak di ujung bilah. Bayangan sisa menyalin anak ayam itu. Pengatur kecepatan (0.25–3×) memperlambat atau mempercepat jalan, ayunan, lesatan, dan lingkaran; keduanya disimpan bersama efek.

### Tab Animasi: tambahkan VFX ke objek
- Panel efek tab Animasi menampilkan VFX Anda: lepas salah satunya ke objek untuk menambahkannya sebagai efek yang mengikuti objek (dengan titik pasang, rentang frame, dan depan/belakang), atau tahan Alt atau lepas ke baris hierarki untuk menambahkan objek VFX anak dengan kuncinya sendiri.
- Panel itu kini hanya menampilkan VFX; efek jejak tebasan sudah dihapus. Pakai VFX Sword Trail sebagai gantinya (secara bawaan menempel di ujung senjata). Jejak tebasan di file animasi yang sudah ada dibuang saat dibuka.
- VFX dalam animasi ikut diekspor: digambar ke GIF, APNG, PNG frame, dan MP4, serta dikirim ke Unity dan Godot seperti dijelaskan di dua bagian berikut.

![Animasi serangan dengan VFX yang diputar di tab Animasi](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx.gif)

### Unity: VFX berjalan di game persis seperti di Chickxel
- Ekspor animasi ke Unity punya mode VFX bawaan yang baru, Runtime Chickxel: simulasi partikel Chickxel sendiri berjalan di dalam Unity dan menggambar VFX dari gerakan objek yang sebenarnya, sehingga VFX yang bergerak di Unity terlihat sama seperti saat bergerak di Chickxel. VFX jejak dan pita tetap berupa jejak, dengan piksel yang sama.
- Chickxel menaruh runtime (ChickxelVfxRuntime.dll dan skrip ChickxelVfx) sekali ke proyek Unity, di Assets/Chickxel/VfxRuntime, dan menulis satu file efek (.bytes) per VFX. Di prefab, tiap VFX adalah node ChickxelVfx di bawah objeknya; klip animasi memulainya serta menyalakan dan mematikan emisi.
- Karena mengikuti gerakan yang sebenarnya, VFX juga bereaksi saat game Anda memindahkan, memutar, atau menskalakan objek, bukan hanya selama klip yang diekspor.
- Emitor bayangan sisa juga berfungsi; emitor ini membaca sprite pemiliknya, jadi Chickxel menyalakan Read/Write untuk atlas yang ditulisnya.
- Frame piksel dan Partikel mesin masih tersedia di daftar VFX pada baris ekspor. Godot belum punya runtime dan mendapat frame piksel.

![Animasi yang sama berjalan di Unity dengan Runtime Chickxel](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-unity.gif)

![Animasi yang sama di Unity saat kode game menggerakkan karakter](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-unity-move.gif)

### Godot dan Unity: VFX sebagai frame piksel, dan ekspor yang lebih mirip tab Animasi
- VFX bisa dikirim ke Unity dan Godot sebagai frame piksel: setiap VFX dipanggang persis seperti yang digambar tab Animasi, satu sprite per frame scene, sehingga jejak piksel tetap berpiksel dan efek seperti duri es juga tampil saat Anda menggeser jendela Animation Unity atau editor Godot. Godot mendapatkannya secara bawaan; di Unity, pilih "Frame piksel" di kotak VFX jendela ekspor sebagai ganti Runtime Chickxel bawaan. "Partikel mesin" mempertahankan ekspor sistem partikel sebelumnya (bisa diedit di mesin game, tetapi tampilannya berbeda).
- Objek yang didorong ke arah kamera (Posisi Z) juga digambar di depan di Unity dan Godot, seperti di tab Animasi, sehingga pedang dan jejaknya tidak lagi tersembunyi di belakang badan. Di Godot urutannya juga mengikuti Z saat berubah di tengah animasi.
- Tag gambar, posisi, atau nilai lain yang tetap sama sepanjang satu animasi tetapi berbeda di animasi lain kini disimpan di animasi itu, sehingga mesin game tidak lagi menampilkan frame pedang dari animasi pertama atau nilai yang tersisa dari animasi sebelumnya.
- Jejak pita tidak lagi meninggalkan titik bulat di ujung saat senjata melambat. Di Godot jejak ini juga menipis dan memudar menurut usia seperti di Chickxel dan tidak lagi tertinggal satu frame.
- Waktu kunci klip Unity ditulis dengan tepat, sehingga menggeser jendela Animation ke suatu frame menampilkan sprite frame itu, bukan sesekali sprite frame sebelumnya.

![Animasi yang sama berjalan di Godot 4 dengan VFX frame piksel](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-godot.gif)

### Lihat VFX seperti yang ditampilkan Unity atau Godot
- Sakelar Chickxel / Unity / Godot baru di bagian atas pratinjau VFX dan tab Animasi menampilkan efek seperti tampilan efek yang diekspor di mesin itu. Kedua tab berbagi pengaturan ini; ekspor dan sprite sheet tidak terpengaruh.
- Tampilan Unity: jejak pita menipis sepanjang panjangnya alih-alih menurut usia, pencampuran dilakukan dalam warna linear seperti proyek URP (bagian tembus pandang terlihat lebih terang), bentuk lebar yang diarahkan ke satu arah menyebar seperti sistem partikel yang diekspor, dan tab Animasi mempertahankan urutan gambar frame pertama.
- Tampilan Godot: emisi per jarak hilang di ekspor VFX (atau diubah menjadi laju tetap di ekspor animasi), jejak partikel menggantikan gambar partikel, dan hambatan serta kecepatan ke luar bekerja seperti scene yang diekspor.
- Kedua tampilan mesin menyembunyikan emitor bayangan sisa (mesin game tidak punya fitur itu) dan menampilkan semburan pada frame jatuh temponya, termasuk waktu 0. Partikel tetap memakai angka acak yang berbeda di tiap mesin, jadi hanya gaya, waktu, dan bentuknya yang cocok.

### Pratinjau mesin yang mulus di Ekspor animasi
- Untuk ekspor Unity dan Godot, pratinjau di jendela Ekspor animasi kini diputar seperti di mesin game: sprite bergerak, berputar, dan berubah skala di antara sel piksel pada 50 frame per detik alih-alih melompat satu piksel penuh sekaligus.
- Ekspor GIF, PNG, dan sprite sheet tetap mempratinjau persis frame yang ditulis ke file.

### Ekspor VFX juga menulis versi piksel dan langsung siap dipakai
- Mengekspor VFX ke Unity atau Godot kini secara bawaan juga menulis **versi piksel**: efek yang dipanggang menjadi frame piksel seperti pratinjau, berupa sprite sheet yang sudah dipotong dengan animasi dan objek siap pasang (prefab Unity dengan SpriteRenderer dan Animator, atau scene AnimatedSprite2D Godot). Nama filenya berakhiran `_pixelart`.
- Matikan dengan **Ekspor juga versi piksel** di jendela ekspor, tempat Anda juga mengatur laju framenya. File partikel ditulis seperti sebelumnya.
- Pada pemakaian pertama, folder ekspor sudah terisi: Assets/VFX dari proyek Unity terbaru Anda, folder vfx dari proyek Godot terbaru Anda, atau Documents/Chickxel/VFX. Folder yang tidak ada kini ditampilkan sebagai peringatan.
- Mengganti target ekspor tidak lagi sesekali mempertahankan daftar file target sebelumnya.

### Penanda event dan suara di tab Animasi
- Timeline punya baris event di bagian atas. Klik dua kali tempat kosong, pakai menu klik kanan, atau tombol bendera di bilah pemutaran untuk menambah penanda; seret penanda seperti kunci, dan pilih beberapa untuk menyalin, menempel, atau menghapusnya (bisa diurungkan).
- Inspektur mengatur nama, nilai (teks, bilangan bulat, atau desimal), jenis (event atau suara), dan file suara (WAV, OGG, atau MP3) penanda yang dipilih.
- Saat pemutaran, penanda menyala ketika dilewati kepala putar dan penanda suara memutar suaranya. Tombol pengeras suara di bilah pemutaran mematikan suara (format yang bisa didengar: WAV di Windows, WAV dan MP3 di macOS, WAV dan OGG di Linux).
- Mengekspor ke Unity menulis Animation Events klip dan skrip penerima `{name}Events.cs` pada prefab (melaporkan tiap nama dan nilai lewat EventFired dan onEvent, serta memutar penanda suara lewat AudioSource). File suara disalin ke folder ekspor.
- Mengekspor ke Godot membuat node akar scene memancarkan sinyal `anim_event(event_name, value)`, dan penanda suara diputar lewat track audio AudioStreamPlayer. Ekspor GIF, APNG, PNG, dan MP4 tidak memuat penanda maupun suara.

![Penanda event dan suara di timeline tab Animasi](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-events.png)

### Animasi: buka kembali animasi Unity dan Godot
- **Buka file mesin game** di tab Animasi membuka animasi dari prefab, klip, atau controller Unity, atau scene Godot 4 (.tscn), sebagai animasi baru. Mengeklik dua kali file itu di peramban file atau melepasnya juga bisa.
- Yang dibawa masuk: pohon objek, kunci posisi, rotasi, skala, aktif, dan opasitas, pergantian sprite, serta beberapa animasi sekaligus. Bentuk di antara kunci menjadi easing yang cocok, atau kurva yang disetel manual jika tidak ada yang cocok.
- Animation Events di klip serta track metode dan audio Godot masuk sebagai penanda event dan suara. File yang diekspor dari Chickxel mendapatkan kembali nama penanda, nilai, dan file suaranya; event yang dibuat di mesin game membawa nama fungsi dan satu argumennya.
- Berfungsi untuk file yang diekspor dari Chickxel maupun prefab dan scene 2D yang dibuat di mesin game. File asli tidak diubah; menyimpan akan membuat file animasi Chickxel.
- Hal yang tidak bisa dibawa, seperti partikel, skinning tulang, tint sprite, dan nilai skrip, dilewati dan didaftar sekali. VFX yang diekspor sebagai frame piksel kembali sebagai objek biasa yang berganti gambar.

### Animasi: tombol rekam
- Bilah pemutaran punya tombol **Rekam** merah, yang menyala saat tab dibuka. Selama menyala, memindahkan, memutar, atau menskalakan objek di panggung atau di inspektur membuat kunci di frame saat ini, seperti sebelumnya.
- Matikan untuk mengatur pose awal tanpa membuat kunci: nilai tanpa kunci mengubah nilai awalnya, dan nilai yang sudah punya kunci menggeser seluruh animasinya sebesar perubahan itu.

### Panel impor tab Animasi: tab Terbaru dan tab ikon
- Tombol di atas panel impor kini berupa tab ikon saja: File, Animasi, Dokumen terbuka, dan Terbaru yang baru. Arahkan kursor ke tab untuk melihat nama dan fungsinya.
- Terbaru menampilkan gambar dan dokumen yang Anda tambahkan di tab Animasi serta file animasi yang Anda buka atau simpan di sana, diikuti file yang baru dibuka di layar Gambar.
- Di Terbaru, klik dua kali file untuk membukanya, atau seret ke panggung atau tekan Tambah untuk menambahkannya sebagai objek.

![Tab Terbaru di panel impor tab Animasi](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-import-recent.png)

### Unggahan galeri dari tab Animasi: GIF mulus dan file animasinya
- Mengunggah ke galeri dari tab Animasi kini dimulai dengan GIF semua frame, digambar mulus di antara kunci hingga 50 frame per detik. Animasi panjang memakai frame per detik lebih sedikit agar semua frame muat dalam batas frame galeri.
- **Bagikan juga file animasi yang dapat diedit (.chickxel-anim)** mengunggah file animasi, beserta semua animasinya, sebagai ganti file gambar. Jalur folder di komputer ini dihapus.
- Halaman gambar itu di chickxel.com menawarkan gambar (PNG/GIF) dan file animasi sebagai unduhan terpisah. File animasi punya ikon sendiri dan catatan bahwa file itu dibuka di tab Animasi Chickxel.

### VFX di toko: pratinjau beranimasi, terbitkan dengan tombol toko
- Menerbitkan VFX kini membuat pratinjau beranimasi: efek diputar sekali (atau satu putaran ulang), bersama anak ayam pratinjau jika efek punya gerakan pratinjau atau bayangan sisa (seperti di halaman VFX), dibingkai agar seluruh efek muat. VFX bawaan diperbarui ke versi 1.0.3 dengan pratinjau ini.
- Di tab Bengkel (termasuk halaman VFX-nya), tombol toko di samping akun Anda menerbitkan apa yang sedang Anda kerjakan (VFX, efek, bentuk kuas, atau kuas), seperti tombol terbitkan milik layar itu sendiri. Tooltipnya menyebutkan apa yang akan diunggah.
- Di tab alat yang tidak punya apa pun untuk diterbitkan (Piksel ke 3D, Model 3D, Pikselkan), dan saat item saat ini tidak bisa diterbitkan, tombol itu dinonaktifkan.

### Buka file Aseprite (.aseprite, .ase)
- Impor Aseprite (.aseprite, .ase): membuka dokumen Aseprite dari Buka, seret dan lepas, atau peramban file membuat dokumen baru yang mempertahankan layer dan grup, durasi frame, cel tertaut, tag (nama, rentang, arah, warna), visibilitas, kunci, opasitas, dan cel yang melewati kanvas. File asli tidak disentuh; menyimpan akan menulis file .chickxel baru.
- Semua 19 mode campur layer dipertahankan, begitu pula mode campur dan opasitas grup.
- Dokumen terindeks dibuka sebagai dokumen terindeks, dengan palet dokumen yang cocok slot demi slot dengan palet file. Palet dokumen RGBA menjadi palet dokumen (daftar warna). Dokumen skala abu-abu dikonversi ke RGBA, dan layer tilemap diratakan menjadi piksel.
- Slice menjadi wilayah (hitbox): nama, warna, posisi dan ukuran per frame, bagian tengah 9-slice, pivot, dan data pengguna. Mengekspor JSON format Aseprite menulis slice yang sama dengan aslinya. Data pengguna layer dan tag juga dipertahankan.
- Apa pun yang tidak bisa diimpor apa adanya (z-index cel, layer referensi, piksel semitransparan di dokumen terindeks, data pengguna yang melekat pada dokumen atau cel, dan sebagainya) didaftar sekali tepat setelah dibuka.
- File Aseprite muncul di peramban file dengan thumbnail frame pertama (termasuk mode campur), dan Info file menampilkan ukuran serta jumlah framenya. Melepas file itu ke kanvas menambahkan gambar yang diratakan sebagai layer.

![File Aseprite yang dibuka beserta layer dan tagnya](https://1000pro-1997.github.io/Chickxel/assets/changelog/aseprite-open.png)

### Buka dokumen Photoshop (PSD)
- File > Buka, melepas ke jendela, dan peramban file kini membuka file .psd dan .psb sebagai dokumen baru yang mempertahankan layernya. Grup menjadi layer dengan anak, dan nama layer, visibilitas, opasitas, serta gambar di luar kanvas masuk apa adanya.
- Mode campur (18 di antaranya, seperti Kali, Layar, dan Overlay) menjadi mode campur layer, clipping mask menjadi "Kliping ke Layer di Bawah", dan mask layer menjadi layer mask tepat di atas layer yang disembunyikannya (termasuk mask grup, kepadatan mask, dan mask yang dinonaktifkan). Mode campur yang tidak dimiliki Chickxel diganti dengan yang paling mirip, dan layer yang terpengaruh didaftar.
- Layer teks, smart object, dan isian diimpor sebagai piksel yang tersimpan di file, dan layer penyesuaian dilewati. Apa pun yang tidak bisa dibawa apa adanya, seperti gaya layer dan feather mask, didaftar sekali setelah dibuka.
- Dokumen RGB, skala abu-abu, terindeks, dan bitmap dibaca apa adanya, kanal 16 dan 32 bit dikurangi menjadi 8 bit, dan CMYK serta Lab dikonversi ke warna yang mirip tanpa profil warna.
- Dokumen besar menampilkan kemajuan saat dibuka dan bisa dibatalkan. Satu sisi kanvas bisa mencapai 16384 piksel.
- PSD asli tidak pernah diubah. Saat menyimpan, Anda ditanya di mana file .chickxel akan ditaruh.
- Peramban file menampilkan thumbnail PSD, dan melepas PSD ke kanvas menambahkan gambar yang diratakan sebagai layer.

![Dokumen Photoshop yang dibuka beserta layernya](https://1000pro-1997.github.io/Chickxel/assets/changelog/psd-open.png)

### Mode campur layer, kliping, dan layer mask
- Mode campur layer: Kali, Layar, Overlay, Gelapkan, Terangkan, Color Dodge, Color Burn, Hard Light, Soft Light, Selisih, Pengecualian, Tambah, Kurangi, Bagi, Rona, Saturasi, Warna, dan Luminositas. Pilih salah satunya di jendela "Campur dan Opasitas…" (klik kanan nama layer di timeline) dan kanvas diperbarui saat Anda memilih. Layer yang punya anak mencampur seluruh subpohonnya sekaligus.
- Kliping ke Layer di Bawah: menampilkan layer hanya di tempat layer tepat di bawahnya digambar (klik kanan nama layer, atau Frame·Layer > Campur, Kliping, Mask). Layer yang dikliping berurutan memakai dasar yang sama.
- Layer mask: "Tambah Mask" membuat layer mask di atas layer yang dipilih; hapus untuk menyembunyikan, gambar untuk menampilkan. Layer apa pun juga bisa dijadikan mask dengan "Gunakan sebagai Layer Mask", dan opasitas mask adalah kekuatannya.
- Baris layer menampilkan tanda campur, kliping, dan mask serta nama mode campurnya.
- Alat AI bisa membaca dan mengubah mode campur, kliping, dan peran mask sebuah layer (`get_document`, `set_layer`).
- Jendela "Opasitas…" layer kini menjadi "Campur dan Opasitas…" dan mempratinjau perubahan di kanvas saat Anda menyetel (Batal mengembalikannya).
- Dokumen yang memakai mode campur, kliping, atau mask disimpan dengan versi file yang lebih baru dan tidak bisa dibuka di versi Chickxel sebelumnya (dokumen yang tidak memakainya tidak terpengaruh).

![Jendela Campur dan Opasitas dengan daftar mode campur](https://1000pro-1997.github.io/Chickxel/assets/changelog/blend-modes.png)

### Mode warna terindeks: ubah satu warna palet dan gambarnya ikut berubah
- Edit > Mode warna bisa mengalihkan dokumen ke warna terindeks. Gambar disimpan hanya dengan palet dokumen (hingga 256 warna), dan menggambar dengan warna lain akan dialihkan ke warna palet terdekat.
- Klik dua kali slot di palet dokumen di bagian atas panel warna untuk mengubah warnanya; semua yang digambar dengan warna itu berubah di semua layer dan frame dalam satu langkah urungkan. Seret slot untuk mengubah urutannya.
- Saat mengonversi, pilih palet dari warna gambar itu sendiri, jumlah warna yang dikurangi, atau salah satu palet aplikasi Anda, dengan dithering opsional.
- Palet dokumen disimpan di dalam file dan bisa disalin ke dan dari palet aplikasi.

![Palet dokumen pada dokumen warna terindeks](https://1000pro-1997.github.io/Chickxel/assets/changelog/indexed-color.png)

### Merapikan palet
- Lihat berapa piksel yang memakai tiap warna, lalu hapus warna yang tidak terpakai, gabungkan warna yang mirip, atau urutkan menurut rona (Edit > Mode warna > Rapikan palet…).

### Ekspor PNG terindeks dan impor PNG berpalet
- Dokumen terindeks mengekspor sheet dan PNG frame sebagai PNG terindeks (palet) pada 1, 2, 4, atau 8 bit, dengan nomor slot yang sama dengan palet dokumen. Anda bisa mematikannya di jendela ekspor.
- Ekspor GIF memakai palet dokumen sebagai palet global.
- Membuka PNG berpalet membuat dokumen terindeks dengan palet itu.

### Hitbox dan titik aksi (wilayah)
- Dokumen gambar kini bisa memuat wilayah bernama: kotak untuk dipakai sebagai hitbox, dan titik untuk dipakai sebagai titik aksi seperti moncong senjata atau posisi tangan. Dengan alat Wilayah yang baru, seret kanvas kosong untuk membuatnya, seret wilayah untuk memindahkannya, dan seret sudut untuk mengubah ukurannya (menempel ke piksel; wilayah boleh berada di luar kanvas).
- Bentuk wilayah diatur per frame dengan kunci. Sebuah kunci berlaku dari framenya sampai kunci berikutnya, dan "Tidak ada mulai frame ini" memungkinkan hitbox hanya ada di frame serangan. Wilayah ikut menyesuaikan saat Anda menambah, memindahkan, atau menduplikat frame, dan saat Anda mengubah ukuran, membalik, atau memutar kanvas.
- Frame·Layer > Wilayah (hitbox, titik aksi)… membuka jendela untuk mengedit nama, jenis, warna, data pengguna, dan koordinat, ditambah bagian tengah 9-slice dan pivot opsional. Timeline menandai frame yang punya kunci untuk wilayah yang dipilih. Tampilan > Tampilkan wilayah menyalakan dan mematikan overlay.
- Wilayah, tag, dan layer bisa membawa data pengguna (teks bebas untuk dibaca kode game Anda).
- Ekspor: `meta.slices` dan `data` tag/layer di JSON format Aseprite, objek BoxCollider2D trigger (dipindahkan serta dinyalakan dan dimatikan per frame oleh klip) dan objek titik di prefab Unity, serta node Area2D, CollisionShape2D, dan Marker2D yang mengikuti frame yang ditampilkan di scene Godot.

![Hitbox dan titik aksi di kanvas dengan jendela Wilayah](https://1000pro-1997.github.io/Chickxel/assets/changelog/regions.png)

### Ekspor tilemap ke Tiled, Unity, dan Godot
- File > Ekspor punya pilihan mesin baru, Tiled. Layer tilemap ditulis sebagai peta JSON Tiled (.tmj) dengan tileset (.tsj + PNG lembar ubin).
- Dengan Unity atau Godot terpilih, Anda bisa menyalakan "Ekspor tilemap juga". Unity mendapat sprite lembar ubin, aset ubin, dan prefab dengan Grid dan Tilemap; Godot (4.3 atau lebih baru) mendapat resource TileSet dan scene dengan node TileMapLayer.
- Pembalikan dan rotasi, ubin besar, ubin beranimasi, lantai bebas, beberapa tileset, serta lantai tersembunyi atau tembus pandang ikut terbawa, sehingga peta terlihat sama di mesin game seperti di Chickxel.
- Padding ubin dan ekstrusi tepi pada lembar ubin mencegah sambungan terlihat di antara ubin di mesin game.
- "Ekspor tileset…" di pengelola tileset mengekspor tileset saja tanpa peta.
- Mengekspor lagi mempertahankan guid dan referensi Unity.
- Aturan ubin otomatis dan bentuk tabrakan tidak diekspor (peta berisi ubin hasilnya).

![Opsi ekspor tilemap di jendela Ekspor](https://1000pro-1997.github.io/Chickxel/assets/changelog/tilemap-export.png)

### Ekspor dan konversi lewat baris perintah
- Ekspor tanpa membuka jendela, dari terminal, file batch, atau CI: `Chickxel export <file|folder>…`. Tanpa format, perintah ini membuat daftar ekspor yang tersimpan di tiap proyek (hasilnya sama dengan mengekspor di aplikasi, termasuk file tilemap Tiled, Unity, dan Godot untuk baris yang ekspor tilemapnya menyala); dengan `--format` (sheet, png, jpg, tga, bmp, atlas, frames, gif, apng, json, unity, godot, godot-scene, mp4) perintah ini menulis satu format itu ke folder `--out`. Tersedia `--scale`, `--tag`, `--frames`, `--recursive`, `--on-save`, `--dry-run`, `--quiet`, `--json`, dan `--log`, dan dokumen animasi (.chickxel-anim) juga diterima.
- `Chickxel pixelate <image|folder>… --preset <name|file>` mengonversi satu folder gambar dengan satu preset Pikselkan (PNG atau .chickxel). `--list-presets` menampilkan nama-namanya dan `--export-preset` menulis preset ke file untuk dipakai di komputer lain. Preset optimasi otomatis yang punya batas waktu bisa memberi hasil yang sedikit berbeda di tiap proses (`--list-presets` menandainya); atur `"Seconds"` ke 0 di file preset jika Anda butuh hasil yang selalu sama.
- Kode keluar adalah 0 (berhasil), 1 (ada yang gagal atau dilewati), dan 2 (pemakaian salah). Baris yang lokasi ekspor tersimpannya menunjuk ke luar folder proyek hanya ditulis dengan `--allow-outside`. `Chickxel --help` menjelaskan cara menjalankannya dari tiap shell.

### Ekspor folder sekaligus
- File > Ekspor folder sekaligus…: mencari proyek di sebuah folder (opsional beserta subfoldernya) dan membuat daftar ekspor tersimpannya sekaligus. Tiap file menampilkan jumlah baris ekspornya; pilih yang Anda mau lalu jalankan, dengan bilah kemajuan, pembatalan, ringkasan hasil, dan daftar kegagalan.

![Jendela Ekspor folder sekaligus](https://1000pro-1997.github.io/Chickxel/assets/changelog/batch-export.png)

### Timelapse menggambar
- Rekam proses menggambar Anda dan ekspor sebagai GIF, APNG, atau MP4 (**File > Ekspor Timelapse…**). Selama perekaman menyala, satu cuplikan dari frame yang sedang diedit disimpan setiap kali dokumen berubah, dan tindakan yang diurungkan tidak masuk ke video.
- Di jendela ekspor, atur panjang total (detik) atau waktu per frame (ms), skala, lama menahan frame terakhir, dan latar belakang (transparan atau warna), lalu periksa hasilnya di pratinjau. MP4 memerlukan ffmpeg.
- Rekaman disimpan di dalam file proyek (.chickxel), hingga 4.000 cuplikan dan 16 MB; lebih dari itu rekaman dijarangkan secara merata. Rekaman tidak disertakan dalam file yang dapat diedit yang diunggah ke galeri.
- Perekaman mati secara bawaan karena membuat file proyek lebih besar. Nyalakan untuk satu dokumen di jendela ekspor (tempat Anda juga bisa menghapus rekamannya), atau untuk semua dokumen baru di **Preferensi > Umum > Timelapse**.

![Jendela Ekspor Timelapse](https://1000pro-1997.github.io/Chickxel/assets/changelog/timelapse.png)

### Dokumen yang belum pernah disimpan dijaga sebagai salinan pemulihan
- Dokumen baru yang belum Anda simpan, dan gambar impor yang belum disimpan sebagai .chickxel, kini disimpan terpisah ke folder pengaturan aplikasi setiap kali pengeditan berhenti sejenak. Jika aplikasi tertutup secara tidak terduga (crash, penutupan paksa, listrik padam), saat dijalankan berikutnya aplikasi menawarkan untuk memulihkan dokumen yang sedang terbuka.
- Dokumen yang Anda tutup tanpa disimpan juga dijaga, selama 7 hari secara bawaan. Pulihkan atau hapus di File > Lihat salinan pemulihan….
- Dokumen yang dipulihkan dibuka sebagai dokumen baru yang belum pernah disimpan, jadi tidak ada file yang ditimpa sampai Anda memilih tempat menyimpan.
- Matikan atau ubah masa simpannya di Preferensi > Umum > Pemulihan (menyala secara bawaan).
- Saat sebuah galat memaksa aplikasi keluar, dokumen berubah yang disimpannya pada saat itu kini muncul di jendela yang sama saat dijalankan berikutnya.

![Jendela salinan pemulihan](https://1000pro-1997.github.io/Chickxel/assets/changelog/recovery.png)

### Pena Bentuk: pilih beberapa bentuk, lalu acak atau berurutan
- Ubin bentuk diawali ubin acak untuk semua bentuk, yang terpilih secara bawaan. Klik satu bentuk untuk memakai hanya bentuk itu, atau Ctrl+klik (⌘ di Mac) untuk memilih beberapa, bahkan yang tidak bersebelahan.
- **Urutan** (Acak atau Berurutan) kini hanya menentukan cara cap berikutnya dipilih di antara bentuk yang dipilih. Ini satu pengaturan untuk Pena Bentuk dan juga berlaku untuk set yang diterima; urutan "Terpilih" yang lama sudah dihapus.

### Obrolan AI: satu percakapan untuk semua AI, pemilih model baru
- AI dan model kini dipilih di satu pemilih: cari semua model, pilih AI di kiri dan modelnya di kanan, dan atur **Upaya** penalaran (Claude dan Codex) dengan penggeser di bawah.
- Tombol pemilih menampilkan AI, model, dan upaya (mis. "Claude Opus 4.8 Sedang"), dan cincin di sampingnya terisi sesuai seberapa banyak konteks percakapan yang terpakai. Arahkan kursor ke sana untuk melihat jumlah token serta batas pemakaian 5 jam dan mingguan Anda (Claude dan Codex).
- Mengganti AI di tengah obrolan mempertahankan percakapan yang sama. AI yang baru menerima ringkasan dari apa yang belum dilihatnya, dan beralih kembali melanjutkan sesi milik AI itu sendiri.
- AI yang belum Anda masuki menampilkan tombol **Login** (atau Instal / Hubungkan) di pemilih sebagai ganti model.
- Obrolan lama dari semua AI ada di satu daftar yang menunjukkan AI dan model mana yang terakhir menjawab. Obrolan yang sudah ada digabung secara otomatis.
- Panel AI di tab alat (pembuat fitur, Model 3D, VFX …) memakai pemilih yang sama.
- Panel AI itu kini terbuka sejak awal. Jika Anda menutupnya, panel tetap tertutup saat alat itu dibuka lagi sampai Anda membukanya kembali.

![Pemilih AI dan model di obrolan AI](https://1000pro-1997.github.io/Chickxel/assets/changelog/ai-model-picker.png)

### AI menaruh varian sejenis ke dalam skin
- Saat AI membuat sekumpulan benda sejenis yang memakai frame yang sama, misalnya lima tanaman dengan masing-masing empat tahap pertumbuhan, AI menggambar tahapnya sekali sebagai frame dan menaruh tiap varian di skin sendiri, sehingga timeline tidak lagi bertambah panjang untuk setiap varian.
- Contoh permintaan baru di bantuan obrolan AI: sprite pertumbuhan untuk lima tanaman, dengan tahap sebagai frame dan satu skin per tanaman.

### Manajer Aset menjadi satu layar, pembaruan diperiksa sekali sehari
- Tab Terinstal, Toko, dan Pembaruan di Manajer Aset digabung menjadi satu layar. Jelajahi toko di situs web dengan Jelajahi toko di bilah alat; Open in Chickxel di situs web membuka jendela berisi paket itu saja, tempat Anda melihat pratinjau dan detailnya lalu menginstalnya. Setelah diinstal, aset itu terpilih di Manajer Aset.
- Aset yang punya versi lebih baru menampilkannya di barisnya dan mendapat tombol perbarui di detailnya. Bilah di atas daftar menginstal semuanya sekaligus dengan Perbarui semua (dengan kemajuan dan pembatalan) dan melewati aset yang Anda ubah setelah mendapatkannya.
- Nyalakan Perbarui otomatis (mati secara bawaan) untuk menginstal versi baru aset yang belum Anda ubah setelah pemeriksaan harian; Anda diberi tahu apa saja yang diperbarui.
- Pembaruan diperiksa sendiri paling banyak sekali sehari (saat aplikasi dijalankan, saat membuka Manajer Aset, serta di tab Bengkel dan Pembuat Efek). Tekan Periksa pembaruan untuk memeriksa saat itu juga. Jika tidak ada yang baru, pemeriksaan hanya butuh satu permintaan.
- Aset terinstal yang ada di toko daring (diterima, bawaan, atau Anda terbitkan) punya tombol **Buka di Situs Web** yang membuka halamannya di chickxel.com.

### Menambahkan efek ke sebagian frame hanya menghitung ulang frame itu
- Menambah, mengubah, atau menghapus efek yang hanya mencakup sebagian frame kini hanya menghitung ulang frame yang hasilnya berubah, di kanvas, thumbnail timeline, dan pratinjau jendela efek. Frame lain mempertahankan gambar jadinya.
- Efek yang menggambar frame lain, seperti Bayangan sisa, tetap menghitung ulang semua frame saat efek yang dilihatnya berubah. Mengubah bayangan sisa itu sendiri saja hanya menghitung ulang framenya.

### Pikselkan: tombol Rapikan menghentikan perapian yang sedang berjalan
- Selama perapian atau optimasi berjalan, tombol Rapikan hijau di samping daftar preset berubah menjadi tombol Hentikan merah; klik untuk menghentikan proses, termasuk preset yang tersisa.

### Perbaikan dan peningkatan lainnya
- Obrolan AI: membuka obrolan tidak lagi meninggalkan "Memeriksa…" di kepala panel dan tombol "Obrolan baru" nonaktif setelah pemeriksaan masuk selesai. Kepala panel menampilkan akun yang masuk, dan "Obrolan baru" membuka daftar obrolan lama.
- Membuka gambar yang file .meta Unity-nya punya kurung tanpa pasangan tidak lagi macet sementara memori terus membengkak.
- GIF yang menyatakan ukuran frame yang mustahil kini dilaporkan sebagai file rusak alih-alih memunculkan galat tak terduga.

## v1.14.175 (2026-12-26)

### VFX (beta)
- Buat efek partikel di editor dan lihat pratinjaunya secara langsung.
- Tambahkan VFX ke animasi dan ekspor ke Unity atau Godot sebagai bingkai piksel atau partikel mesin.

### Bug yang diketahui
- Kesalahan dapat terjadi saat mengekspor VFX.

## v1.14.174 (2026-12-24)

### Efek berat tidak lagi membekukan aplikasi
- Menambahkan efek yang lambat (seperti efek skrip) atau mengubah nilainya tidak lagi membuat aplikasi tidak merespons; thumbnail daftar file untuk dokumen yang belum disimpan dibuat di thread kerja.
- Saat sebuah bingkai dihitung, bagiannya di bilah efek linimasa menjadi gelap dan terisi dari kiri sesuai kemajuan.
- Layar penyimpanan dan ekspor punya tombol **Batal** (atau Esc). Penyimpanan yang dibatalkan membiarkan file sebelumnya apa adanya dan dokumen tetap ditandai berubah.
- Saat menyimpan, bingkai pertama yang sudah dihitung editor dipakai sebagai thumbnail file, sehingga efek berat tidak dihitung dua kali.
- Efek skrip yang berat tetapi selesai (seperti Garis pusaran di kanvas besar yang terisi penuh) tidak lagi dihentikan di tengah jalan karena menjalankan terlalu banyak pernyataan: perhitungan kanvas, penyimpanan, dan ekspor, yang menampilkan kemajuan dan bisa dibatalkan, mengizinkan pernyataan 10 kali lebih banyak.

### Pengaturan performa: memori, perhitungan paralel, dan cache disk
- Preferensi punya tab baru **Performa**. Tidak ada opsi yang mengubah gambar hasilnya.
- **Pakai ulang array besar dan kembalikan memori yang tak terpakai**: efek skrip memakai ulang array angka besarnya alih-alih membuat yang baru di setiap bingkai, dan setelah 2 detik tanpa perhitungan aplikasi mengembalikan memori yang tak terpakai ke sistem.
- **Perhitungan paralel** menentukan berapa banyak bingkai dan thumbnail yang dihitung bersamaan. Otomatis kini juga melihat memori (satu tugas per 2 GB), sehingga komputer bermemori kecil menghitung lebih sedikit sekaligus alih-alih kehabisan memori.
- **Cache disk** menyimpan bingkai yang tidak lagi muat dalam anggaran memori di folder sementara dan membacanya kembali alih-alih menghitung ulang. Ada batas ukuran dan tombol untuk mengosongkannya, dan cache dihapus saat aplikasi ditutup.

### Perbaikan dan peningkatan lainnya
- Pada instalasi Windows dari masa Gpixel, peramban bertanya apakah ingin membuka "Gpixel" untuk tautan Chickxel; sekarang tertulis Chickxel.

## v1.14.173 (2026-12-24)

### Mesin kuas, penumpukan, mode campur, dan kurva input
- Kuas kini punya **Mesin**: Cap, Bulu (bulu yang mengering), Pita (mata pena pipih yang tak putus), Sketsa (garis tambahan ke titik terdekat), dan Partikel (percikan yang terbang lalu jatuh).
- **Penumpukan** menggelapkan bagian yang bertumpuk sesuai aliran, dan **Airbrush** terus menyemprot saat pena diam. Tiap kuas bisa memakai mode campur (Kalikan, Layar, Tindih, Tambah, Gelapkan, Terangkan, Di belakang, Warna), dan **Campur cat** menyeret warna di bawahnya.
- Pola bisa diskalakan, diputar, dan dibalik (garis yang diputar jadi arsiran) atau diambil dari gambar. Kuas bisa mengecap beberapa bentuk berurutan atau acak, dan **Kuas ganda** hanya melukis di tempat cap kedua bertumpuk, atau melubanginya.
- **Tautan input** menghubungkan tekanan, kecepatan, jarak, pudar, arah goresan, acak, kemiringan pena, atau putaran pena ke ukuran, opasitas, aliran, sudut, kebulatan, sebaran, rona, saturasi, kecerahan, atau warna sekunder melalui kurva. Klik kurva kecil untuk mengeditnya dalam ukuran besar.
- Paket kuas yang memakai pengaturan ini memerlukan aplikasi 1.14.173 atau lebih baru.

### AI kuas dan kuas bawaan yang dianggap diterima dari situs
- Bengkel › **Kuas** punya panel **AI**: jelaskan kuas yang Anda mau, lalu AI mengatur nilainya dan menyempurnakannya sambil melihat goresan contoh.
- Tujuh kuas bawaan kini kuas resmi yang diterima (ikon bola dunia) seperti dari situs, sehingga bisa diperbarui. Kuas bawaan yang belum diubah dari versi lama diganti olehnya; **Pulihkan kuas bawaan** di pengelola aset mengembalikan yang dihapus.
- 21 kuas resmi baru di situs memakai mesin baru: bulu kering, pita tinta, pensil sketsa, percikan api, sapuan cat air, daun berguguran, padang rumput, arsiran, raster komik, dan lainnya.

### Menu klik kanan di daftar Bengkel
- Daftar kuas, bentuk kuas, set pena bentuk, dan gradien di Bengkel, serta daftar set di samping kanvas saat mengedit set, punya menu klik kanan.
- Pakai di alat, ganti nama, duplikat, ekspor, terbitkan, salin ke aset Anda, **Perbarui ke versi terbaru** untuk aset dari situs, tampilkan di pengelola aset, dan hapus.
- Berpindah gradien, bentuk kuas, atau set di Bengkel tidak lagi menanyakan penyimpanan perubahan yang tidak Anda buat.

## v1.14.172 (2026-12-22)

### Bengkel: kuas, set pena bentuk, dan gradien
- Tab **Pembuat AI** kini menjadi **Bengkel**, dengan halaman **Efek**, **Bentuk kuas**, **Kuas**, **Pena bentuk**, dan **Gradien**.
- **Kuas**: pilih dan ubah kuas lalu coba di area uji (tekanan dan kecepatan dihitung). Ganti nama, ekspor, dan terbitkan juga di sini; perubahan langsung tersimpan.
- **Pena bentuk**: buat set dari kanvas, seleksi, cel, atau PNG, ubah urutan atau hapus bentuk, lihat pratinjau goresan, lalu pakai di alat atau terbitkan.
- **Gradien**: ubah titik warna dan opasitas, interpolasi, ruang warna, dan dither sambil melihat pita dan contoh piksel, lalu simpan, pakai di alat Gradasi, atau terbitkan.
- Saat sesuatu yang baru pertama kali disimpan, tombol terbitkan di halaman itu berkilau sekali untuk menyarankan penerbitan. Alat Kuas punya tombol **Buat kuas…** dan baris bentuk khusus punya **Buat bentuk kuas…** yang membuka Bengkel.

### Perbaikan dan peningkatan lainnya
- Jika sistem tidak bisa membuka jendela pemilih file, alasannya kini ditampilkan alih-alih tidak terjadi apa-apa (di Linux, dengan petunjuk tentang portal desktop).

## v1.14.171 (2026-12-22)

### Runcingkan awal dan akhir bisa dimatikan
- Grup Dinamika pada alat Kuas punya kotak centang **Runcingkan awal dan akhir**. Jika dimatikan, ketebalan hanya mengikuti tekanan dan kecepatan, jadi ujung tetap tebal saat diangkat sambil menekan kuat.
- Menyalakannya lagi mengembalikan panjang peruncingan terakhir.

### Aset yang diterima tidak bisa diekspor tanpa diubah
- Efek, gradasi, set pena cap, dan kuas yang diterima dari situs web atau file paket tidak bisa diekspor jika belum diubah, begitu pula salinan yang hanya diganti nama. Setelah diubah, kamu bisa mengekspornya sebagai milikmu.
- Saat mengekspor banyak aset, aset terima yang belum diubah dilewati dan jumlahnya diberitahukan.

### Obrolan AI menemukan dan memakai efek dan kuas dari situs web
- Dengan **Cari aset di situs web** aktif (alat yang tersedia di pengaturan menggambar AI, aktif secara bawaan), AI mencari efek atau kuas di situs yang cocok dengan permintaan dan menampilkan kartu di atas kolom input: pratinjau, alasan cocok, **Unduh** / **Tidak**, dan **Lihat di situs web**.
- Jika diunduh, AI menggambar dengannya (menambahkan efek atau mewarnai goresan dengan kuas). Unduhan seperti ini juga dihitung ke jumlah unduhan dan tayangan aset.
- Setelah selesai, kartu **Apakah Anda menyukai asetnya?** muncul; **Suka** menyukai aset itu di situs web (perlu masuk).
- AI kini juga bisa mewarnai dengan kuasmu (mesin yang sama dengan alat Kuas).

### Bentuk, pita, blok, dan gradasi kotor pada alat Gradasi
- Alat Gradasi punya grup baru: **Bentuk** (linear, pantul, radial, belah ketupat, persegi, sudut; ulang, ulang cermin, balik urutan warna), **Pita dan blok** (tingkat warna tegas; satu warna per blok persegi), **Kotor** (kekuatan, ukuran noda, gaya butir/awan/goresan, seed dengan tombol pola baru), dan **Tempat mewarnai**.
- **Tempat mewarnai** bisa membatasi isian ke persegi yang diseret, mempertahankan area transparan (hanya mewarnai di atas gambar dan menjaga opasitasnya), dan mencampur di atas gambar alih-alih menggantinya.
- **Matikan semua efek** kembali ke gradasi linear biasa.

### Bentuk kuas khusus
- Grup Kuas pada Pensil (juga dipakai pensil gradasi, terangkan/gelapkan, dither, kuas ganti warna, dan garis tepi bentuk; bukan Penghapus) dan grup Ujung pada alat Kuas punya bentuk keempat, **Kustom**: pilih bentuk gambar di bawahnya, dan kuas mencap bentuk itu sesuai ukuran kuas. **Pakai transparansi** menentukan apakah bagian semi-transparan dicat lebih tipis atau penuh.
- **Buat bentuk** mengubah seleksi, cel saat ini, atau file PNG menjadi bentuk milikmu (sampai 64 px per sisi); terbitkan dari **Kelola bentuk…** (Pengelola Aset › Kuas) seperti aset lain.
- Situs web punya tab bentuk kuas baru dengan 12 bentuk resmi. Kuas yang memakai bentuk khusus membawa bentuknya saat dibagikan.
- 12 bentuk bawaan sudah tersedia: bintang, hati, daun, rumpun rumput, cipratan, gumpalan awan, kilauan, bulu kuas, butiran kapur, cincin, tetes hujan, dan kepingan salju. Pratinjau menampilkan bentuknya di samping goresan menerus horizontal, bergelombang, dan vertikal dengannya.

### Pembuat AI: bentuk kuas
- Tab **Pembuat Efek** kini menjadi **Pembuat AI**, dengan halaman **Efek** dan **Bentuk kuas**.
- Di **Bentuk kuas**, gambar bentuk khusus piksel demi piksel (tombol kiri mewarnai, kanan menghapus, Opasitas untuk piksel semi-transparan, sampai 64 px per sisi). Mulai dari cel gambar yang terbuka atau pilih bentuk yang diterima atau disimpan untuk diubah.
- Minta panel AI sesuatu seperti "daun maple kecil", dan AI menggambar bentuknya lalu merapikannya sambil melihat goresan contoh. Urungkan mengembalikan bentuk sebelumnya.
- **Simpan** menambahkannya ke daftar bentuk khusus Pensil dan Kuas; **Pakai di Pensil** langsung memakainya dan **Terbitkan…** mengunggahnya ke situs web.

## v1.14.170 (2026-12-22)

### Alat Kuas dengan kuas buatan sendiri
- Alat **Kuas** baru (di slot Pensil) melukis dengan kuas yang Anda atur: bentuk ujung, ukuran, jarak, dan tekstur (titik semprot acak atau pola Bayer tetap), opasitas, dan tepi lembut.
- Kuas bisa meruncing di awal dan akhir goresan, mengubah ukuran dan opasitas menurut tekanan pena serta ukuran menurut kecepatan, dan mengacak posisi, ukuran, rona, saturasi, serta kecerahan. Warna bisa warna utama, sekunder, salah satu secara acak, atau berganti di sepanjang goresan.
- Tersedia enam kuas awal. **Kelola kuas…** membuka filter Kuas baru di Manajer Aset; di sana Anda membuat, menggandakan, mengganti nama, mengimpor, dan mengekspor kuas (`.chickxel-brush`) serta membagikannya dengan **Terbitkan Online**.
- Toko aset di situs web kini punya tab Kuas dengan 26 kuas resmi (enam kuas awal ditambah pena tinta, spidol, kapur, arang, airbrush, dither, kuas tabur, dan lainnya), masing-masing dengan pratinjau goresan dan deskripsi singkat.

![Goresan dengan enam kuas awal](https://1000pro-1997.github.io/Chickxel/assets/changelog/brushes.gif)

### Penstabil, Isi Laso, dan Gosok
- **Penstabil** (0–10) menghaluskan goresan Pensil, Kuas, Penghapus, dan alat seret lainnya; garis menyusul saat Anda berhenti dan berakhir di tempat Anda melepas.
- **Isi Laso** (di slot Isi) mengisi bagian dalam bentuk yang Anda seret.
- **Gosok** (di slot Terangkan/gelapkan) bekerja seperti di Photoshop: mengambil warna dan menyeretnya, makin jauh dengan kekuatan dan ukuran lebih besar, dan tekanan pena menurunkan kekuatan. **Dorong piksel** memindahkan piksel tanpa membuat warna baru, seperti liquify.

![Menggosok melintasi empat garis warna](https://1000pro-1997.github.io/Chickxel/assets/changelog/smudge.gif)

![Isi Laso dengan tombol kiri dan kanan](https://1000pro-1997.github.io/Chickxel/assets/changelog/lasso-fill.gif)

## v1.14.169 (2026-12-19)

### Titik bentuk dan pegangan di grafik animasi
- Di tampilan grafik, lingkaran kecil berlubang (titik bentuk) muncul di kurva di antara kunci. Seret untuk membentuk ruas itu secara langsung; tahan Shift untuk bergerak ke satu arah saja.
- Klik kunci atau titik bentuk untuk menampilkan pegangannya, lalu seret ujungnya untuk mengubah kemiringan dan panjang, seperti di editor kurva Unity atau Blender. Shift mempertahankan panjang, Alt hanya menggerakkan sisi itu.
- Pegangan bisa bebas, sejajar, simetris, atau (untuk titik bentuk) otomatis. Submenu **Pegangan** pada kunci juga menghaluskan, mendatarkan, atau meluruskannya.
- Klik kanan kurva untuk **Tambah titik bentuk di sini**, klik kanan titik bentuk untuk menghapusnya atau mengembalikan ruasnya. Ekspor Unity mempertahankan bentuknya, ekspor Godot memecahnya menjadi kunci per frame.

### Bentuk kurva baru dan gulir linimasa
- Bentuk di menu kunci dipindahkan ke submenu **Kurva**, dengan enam bentuk baru: kubik masuk, keluar, dan masuk-keluar, tarik lalu lewati, mulai elastis, dan mulai memantul.
- Roda mouse di atas kunci kini menggulir ke samping; Shift+roda menggulir ke atas-bawah, Ctrl (Cmd)+roda memperbesar frame, dan Alt+roda memperbesar nilai grafik.
- Menyeret dengan tombol tengah menggeser linimasa.

### Gambar kosong tidak diunggah
- **Unggah ke Galeri** berhenti dengan pesan jika gambar kosong (semua piksel transparan atau satu warna, di semua frame untuk GIF), agar kanvas baru yang belum disentuh tidak terunggah tanpa sengaja.
- **Terbitkan Online** menampilkan galat jika pratinjau daftar kosong. Pratinjau animasi lolos jika ada satu frame yang menampilkan sesuatu.

### Teks bahasa Indonesia, Vietnam, dan Thai
- Tampilan bahasa Indonesia, Vietnam, dan Thai kini menampilkan terjemahannya; sebelumnya muncul dalam bahasa Inggris.

## v1.14.168 (2026-12-07)

### Ekspor Unity memakai ulang yang sudah diekspor file sumber
- Mengekspor animasi ke Unity tidak lagi mengemas salinan kedua dari gambar yang sudah diekspor file .chickxel sumber: atlas layer PNG tanpa mesin juga dipakai (diubah ke Unity di tempat, guid dari Unity tetap), begitu pula PNG biasa dari dokumen dengan satu layer dan satu skin.
- Memindahkan pivot di animasi tidak lagi membuat salinan: objek tetap memakai sprite sumber dan SpriteRenderer-nya dipasang pada anak Sprite yang digeser sebesar selisihnya.
- Jika ada yang kurang, sebuah jendela menunjukkan apa yang dilakukan pada tiap file sumber (ekspor ulang, ubah ke Unity, tambah layer dan skin, atau buat baru hanya bila tidak ada yang bisa dipakai) dan objek mana yang masuk ke atlas animasi sendiri, dengan Export to sources disorot.

### Nama file Korea di macOS
- File yang disimpan dan diekspor Chickxel di macOS kini memakai nama Korea tergabung, sehingga Unity dan alat lain tidak lagi menampilkan hurufnya terpisah.
- Menyimpan ulang file lama juga memperbaiki nama dan .meta-nya.

### Nama animasi dan baris ekspor
- Animasi baru diberi nama dokumen sumbernya, bukan "Layer 1", di jendela simpan maupun nama ekspor; baris ekspor yang masih memakai nama bawaan mengikuti nama file saat disimpan.
- Baris baru di daftar ekspor Gambar dan Animasi dimulai dengan "buat juga saat menyimpan" aktif.

## v1.14.167 (2026-12-07)

### Ekspor Unity memakai sprite dari file sumber
- Mengekspor animasi ke Unity tidak lagi mengemas salinan gambarnya sendiri: prefab dan klip merujuk ke sprite layer yang diekspor oleh file .chickxel sumber. Jika sprite itu tidak ada atau sudah usang, aplikasi menanyakan apakah ekspor Unity perlu ditambahkan ke file sumber (semua skin disertakan, dengan Sprite Library bila ada skin) lalu menyimpannya di sana. Gambar yang tidak ditemukan tetap masuk ke atlas milik animasi itu sendiri.

### Ekspor animasi yang halus
- Ekspor GIF, APNG, PNG, MP4, dan tab baru menggambar di antara key seperti pemutaran Halus di panggung (sekitar 50 frame per detik). Matikan Gambar di antara key untuk mendapatkan satu gambar per frame adegan. Jendela ekspor kini memiliki pengaturan gambar (skala, tepi halus, gambar di antara key), dan pratinjaunya diputar dengan cara yang sama.

### Zoom dan geser di pratinjau
- Gulir di atas pratinjau Gambar atau pratinjau Animasi untuk zoom di sekitar mouse, dan seret dengan tombol mouse mana pun untuk menggeser. Tombol zoom lalu menampilkan Manual; memilih Pas atau suatu kelipatan akan memusatkan kembali. Klik tanpa menyeret tetap membuka jendela besar (kiri) atau menu (kanan).

### Pratinjau animasi yang selalu diputar
- Panel Pratinjau di atas inspektor pada tab Animasi selalu diputar, terpisah dari bilah pemutaran: menggambar seperti panggung (piksel, efek, dan pengaturan Halus yang sama) dan memiliki tombol yang sama dengan pratinjau Gambar: putar/jeda dengan pengaturan loop, FPS, zoom, dan latar belakang. Pilih animasi yang ditampilkan; gulir untuk zoom dan seret untuk menggeser (tombol zoom menampilkan Manual, dan memilih Pas atau suatu kelipatan memusatkan kembali). Saat Latar aktif, pratinjau menampilkan gambar latar di tempat yang sama seperti di panggung, dengan warna latar belakang pilihan di sekelilingnya. Lipat panel ini, atau tampilkan di samping panggung dengan tombol pisah di ujung kanan bilah tab file (atau di bilah judulnya), sehingga panggung terbagi dua.

## v1.14.166 (2026-12-06)

### Thumbnail daftar file langsung mengikuti suntingan
- Daftar file menampilkan gambar terkini dari dokumen yang terbuka sesaat setelah setiap suntingan, termasuk suntingan yang dibuat AI melalui MCP, tidak hanya setelah berpindah tab.
- File yang berubah di disk tidak lagi mempertahankan thumbnail lamanya sampai aplikasi dimulai ulang.

### Lebih banyak bentuk 3D: prisma, piramida bersisi n, polihedron beraturan, kapsul, pipa, dan pembulatan
- Bentuk 3D di Piksel ke 3D menambahkan Prisma, Polihedron beraturan, Kapsul, dan Pipa. Prisma dan piramida menerima jumlah sisi dari 3 hingga 12 (segitiga, segi lima, segi enam, dan seterusnya).
- Polihedron beraturan membuat tetrahedron, oktahedron, dodekahedron, atau ikosahedron yang memenuhi kotak bentuk.
- Pembulatan membulatkan setiap tepi kotak atau tepi samping prisma; prisma bersisi 4 yang menghadap depan menjadi persegi panjang membulat.
- Pipa adalah silinder berongga yang ketebalan dindingnya diatur dengan Tabung.

### Obrolan AI dengan kunci API, Ollama, OpenRouter, Grok, dan DeepSeek (beta)
- Claude, Codex, dan Gemini juga dapat berjalan dengan kunci API alih-alih masuk akun: tempel kunci di layar masuk; kunci hanya disimpan di komputer ini dan diteruskan ke CLI.
- AI baru di daftar obrolan berbicara langsung dengan API-nya tanpa CLI: OpenRouter, Grok (xAI), dan DeepSeek dengan kunci API, serta Ollama dengan model yang berjalan di komputer ini.
- Mereka memakai alat editor yang sama dengan AI lainnya; model yang kurang baik menangani alat mungkin tidak bisa banyak membantu. DeepSeek tidak dapat melihat gambar.
- Kunci yang tersimpan dapat dihapus di Status AI dan Pengaturan.
- Saat diminta membuat atau merapikan file, AI (obrolan dan koneksi eksternal) kini mengarah ke satu proyek Chickxel yang rapi: urutan sebagai frame bertag, varian berukuran sama (tile, senjata, monster) sebagai skin dari satu layer.

### AI dapat membuat animasi: layer objek 3D dan tab Animasi
- AI (obrolan dan Koneksi AI Eksternal) dapat memutar, memindahkan, dan menskalakan layer objek 3D per frame, mengisi putaran halus di antara dua key, memindahkan pivotnya, dan menambahkan file model 3D sebagai layer 3D baru.
- AI dapat bekerja di tab Animasi: menambahkan gambar, membuka dokumen (layer 3D menjadi objek 3D) atau objek grup kosong, mengubahnya, mengatur dan menghapus banyak keyframe sekaligus dengan easing, mengubah pengaturan adegan, melihat frame hasil render, dan menjadikan hasilnya tab baru.
- AI dapat mengumpulkan file gambar terpisah ke dalam satu dokumen sebagai skin dari satu layer (satu skin per file): gambar tunggal menjadi satu frame, sprite sheet dipotong menjadi frame (grid ditemukan otomatis, atau ukuran sel atau jumlah tertentu), file animasi mempertahankan frame-nya. Kanvas membesar dan frame ditambahkan sesuai kebutuhan.
- Dua grup alat baru di pengaturan alat AI, Layer objek 3D dan Tab Animasi, dapat dimatikan seperti yang lain. Setiap perubahan AI di tab Animasi adalah satu langkah urungkan di sana.

### Bahasa Indonesia, Vietnam, dan Thai
- Aplikasi kini dapat ditampilkan dalam bahasa Indonesia, Vietnam, dan Thai, sehingga memiliki 14 bahasa yang sama dengan situs web. Pilih salah satunya di Preferensi > Umum > Bahasa.
- Efek buatan AI juga diterjemahkan ke bahasa-bahasa ini, dan daftar bahasa efek menampilkan bahasa Portugis sebagai `pt-BR`, kode yang dipakai aplikasi, sehingga terjemahan Portugis ditandai selesai.

### Memilih, menyeret, dan menghapus beberapa objek animasi
- Di daftar Objek, Ctrl+klik menambahkan atau melepas satu objek dan Shift+klik memilih rentang; seret atau hapus semuanya sekaligus.
- Menghapus induk kini juga menghapus anak-anaknya, alih-alih memindahkan mereka naik satu tingkat.
- Menekan baris lagi tepat setelah memilihnya memulai seret, bukan ganti nama; klik ganda lalu lepas untuk mengganti nama.

### Beberapa animasi seperti jalan dan serang dalam satu file animasi
- Pilih dan tambahkan animasi di awal bilah pemutaran tab Animasi, seperti klip animasi Unity. Objek dan hierarki dipakai bersama; hanya key yang berbeda per animasi.
- Menunya menduplikat, mengganti nama, mengurutkan ulang, dan menghapus animasi, serta mengatur apakah masing-masing berulang di mesin game. Semuanya disimpan dalam satu file `.chickxel-anim`.
- Ekspor Unity menulis satu klip per animasi sebagai state dari Animator Controller; ekspor Godot memasukkan masing-masing ke AnimationPlayer. Animasi pertama dalam daftar diputar secara default.
- Menyeret dokumen yang terbuka ke panggung kini menempatkan pusatnya di bawah mouse, sama seperti menyeret file.

### Menyalakan dan mematikan objek animasi dengan kotak centang, dengan key per frame
- Setiap baris di daftar Objek kini diawali kotak centang, seperti menyalakan atau mematikan GameObject di Unity. Menghapus centang menyembunyikan objek dan anak-anaknya.
- Mengubah kotak centang memasang key di frame saat ini, sehingga objek dapat muncul dan menghilang selama animasi. Timeline menampilkannya sebagai baris Terlihat yang berganti tepat pada key-nya.
- Ekspor Unity menulisnya sebagai kurva GameObject active (m_IsActive); ekspor Godot sebagai track visible.

### Ekspor animasi (GIF, APNG, PNG, MP4), dikelompokkan di daftar file, dan unggah ke galeri
- Ekspor… di bagian bawah tab Animasi menulis setiap animasi sebagai GIF, APNG, PNG per frame, atau MP4 (memerlukan ffmpeg). File diberi nama `{nama file}@{animasi}` dan secara default diletakkan di samping file animasi.
- File `.chickxel-anim` kini tampil di daftar file dengan thumbnail frame pertama, dengan file hasil ekspor dikelompokkan di bawahnya. Mengklik salah satunya membukanya di tab Animasi (File > Buka juga bisa).
- Unggah ke Galeri saat tab Animasi tampil merender animasi yang dipilih dan mengunggahnya sebagai GIF atau PNG.

### Memilih skin untuk objek animasi
- Layer yang memiliki skin kini menampilkan nama skin saat ini di sisi kanan barisnya di daftar Objek; klik untuk beralih ke skin lain.
- Semua skin masuk dengan ukuran dan pivot yang sama, sehingga peralihan menjaga objek tetap di tempatnya, dan skin disimpan di file animasi.

### Klik ganda di daftar file tab Animasi membuka file di Menggambar
- Klik ganda pada gambar di daftar file tab Animasi kini beralih ke layar Menggambar dan membukanya. Untuk menambahkannya sebagai objek, seret ke panggung atau gunakan Tambah gambar.
- File animasi (.chickxel-anim) tetap terbuka di tab Animasi saat diklik ganda.

### Melipat panel file tab Animasi
- Tombol folder di bagian atas bilah alat tab Animasi melipat dan membuka panel File dan Dokumen terbuka di sebelah kiri, seperti panel file di layar Menggambar. Panel tetap terlipat di lain waktu.

### Menyalin, memotong, dan menempel objek animasi
- Di daftar Objek, Ctrl+C, Ctrl+X, dan Ctrl+V menyalin dan menempel objek yang dipilih bersama anak-anaknya (juga di menu klik kanan). Objek juga dapat ditempel ke file animasi lain.
- Duplikat (Ctrl+D) kini juga menyalin anak-anaknya dan bekerja pada beberapa objek terpilih sekaligus.
- Keyframe yang dipilih bisa disalin (Ctrl+C), dipotong (Ctrl+X) dan ditempel (Ctrl+V) di frame sekarang dengan jarak, nilai, dan kurva yang sama; key dari satu objek ditempel ke objek yang dipilih. Juga ada di menu klik kanan key.

### Edit di Gambar untuk objek animasi
- Klik kanan objek dan pilih Edit di Gambar untuk beralih ke layar Menggambar, membuka file atau dokumen terbuka asalnya, dan memilih layer dengan nama yang sama.
- Jika sumbernya tidak ditemukan, gambarnya dibuka sebagai tab dokumen baru.

### Pemutaran gambar animasi dimulai dari tag pertama dan tetap setelah key dihapus
- Dokumen bertag yang ditambahkan ke tab Animasi kini pada awalnya hanya memutar tag pertamanya. Tanpa tag, semua frame diputar seperti sebelumnya.
- Menghapus semua key pemutaran di grup Animasi pada inspektur kini mempertahankan apa yang sedang diputar (tag, frame, rentang, perulangan, dan kecepatan), sama seperti menghapus key posisi mempertahankan posisi.

### Satu jendela ekspor untuk animasi (Ctrl+E)
- Di tab Animasi, Ctrl+E atau Ekspor… di bagian bawah memilih GIF, APNG, PNG per frame, MP4, Unity, atau Godot dalam satu jendela. Tombol Unity dan Godot yang terpisah dipindahkan ke dalamnya.

### Tombol Animasi di panel impor Animasi
- Panel impor di sebelah kiri tab Animasi memiliki tombol Animasi baru yang hanya menampilkan file animasi (.chickxel-anim). Klik ganda salah satunya untuk membukanya.

### Efek induk terlihat sama di Animasi seperti di Menggambar
- Efek pada layer induk yang diatur ke Gabungan dengan anak (misalnya garis tepi di sekeliling karakter) dibagi ke bagian-bagian saat dibawa ke Animasi, seolah-olah setiap bagian digambar dengannya: piksel yang diubah efek masuk ke bagian yang tergambar di sana, dan piksel baru di sekitar gambar (garis tepi, bayangan) masuk ke bagian terdekat. Karakter terlihat sama seperti di Menggambar, dan memutar satu bagian ikut membawa bagian garis tepinya sendiri.
- Terapkan permanen kini juga berfungsi untuk efek Gabungan dengan anak. Piksel yang berubah dibagi ke layer anak dengan cara yang sama (bagian membesar agar muat).
- Opasitas layer masuk sebagai opasitas objek alih-alih dipanggang ke gambar, sehingga induk juga memudarkan anak-anaknya.

### Efek animasi: jejak tebasan
- Tombol efek baru di bawah tombol file pada bilah alat Animasi membuka daftar Efek animasi di kolom kiri, seperti daftar efek di Menggambar: sendirian ia memenuhi kolom, bersama file keduanya membaginya atas dan bawah. Setiap efek menampilkan pratinjau bergerak, dan ada kotak pencarian. Seret efek ke baris objek di timeline (dimulai di frame itu) atau ke objek di panggung; klik ganda menambahkannya ke objek yang dipilih.
- Jejak tebasan menggambar bulan sabit di tempat senjata diayunkan. Secara default digambar halus pada resolusi layar: tepi luar yang terang dan bagian dalam tembus pandang yang memudar. Dengan Warnai dalam piksel gambar tampilan yang sama diubah menjadi pixel art pada grid piksel gambar: kecerahan setiap piksel menjadi salah satu dari tiga nada (tepi, terang, warna pita) dan bagian dalam yang tembus pandang mempertahankan tiga tingkat opasitas (35, 65, 100%), dengan piksel tunggal yang tersesat dihapus. Warna pita dapat berupa warna solid atau gradien, seperti warna efek di Menggambar: gradien berjalan dari kepala jejak ke ekornya, atau, sebagai satu warna yang berubah seiring waktu, berubah saat efek diputar: tepi terbaru terang, bagian lama menipis, ter-dither, dan memudar beberapa frame setelah efek berakhir. Piksel terjauh dari pivot objek diambil sebagai ujung, jadi letakkan pivot di gagang.
- AI dapat mengelola animasi di tab Animasi (baru, pilih, ganti nama, perulangan, hapus) dan menempatkan gerakan yang berbeda ke animasinya sendiri yang bernama, alih-alih menambahkan key setelah animasi saat ini.
- Jendela obrolan AI: saat jendela sempit, tombol Gambar, Lampirkan kanvas, Papan sketsa, dan Hanya file saat ini mengecil (ikon tetap, nama dipersingkat; arahkan kursor untuk melihat nama lengkap dan deskripsi), dan Kirim selalu tetap terlihat penuh.
- Tab Animasi tidak lagi ditandai beta; sebagai gantinya Efek animasi yang ditandai beta.
- Efek tampil sebagai bilah di timeline: seret untuk memindahkan, seret ujungnya untuk memperpanjang, klik kanan atau Delete untuk menghapus. Pengaturan efek (frame, warna, panjang jejak, awal pita, dither, di depan) muncul di bagian atas inspektur. Setiap animasi menyimpan efeknya sendiri, dan efek ikut digambar ke ekspor GIF, video, dan gambar.

### Timeline animasi: baris Semua dan tanda key
- Baris teratas timeline, Semua, mengumpulkan key setiap objek per frame. Klik key di sana untuk memilih (dan menyeret) semua key di frame itu, atau klik namanya untuk memilih semua key.
- Frame yang memiliki key apa pun mendapat tanda kecil di bawah nomor frame.

### Animasi dibuka kembali di tempat terakhir Anda
- File animasi dibuka di tab di atas panggung, seperti dokumen di Menggambar. Baru dan Buka menambahkan tab, dan setiap tab menyimpan urungkan, seleksi, dan frame-nya sendiri.
- File animasi yang terbuka di tab Animasi dibuka lagi saat Chickxel dimulai berikutnya, dengan tab yang sama terpilih.
- Latar dan tombol snap dipindahkan ke bilah atas, di samping tombol AI (keduanya tetap di atas panggung saat Animasi berada di jendelanya sendiri).
- Membuka file animasi langsung membawa perubahan dari dokumen yang tertaut (efek baru dan sebagainya), tidak hanya setelah mengunjungi Menggambar.

### Efek yang ditambahkan ke layer dengan anak juga mencakup anak-anaknya
- Efek yang ditambahkan ke layer yang memiliki anak (misalnya karakter) kini sejak awal diterapkan pada gambar gabungan dengan anak-anaknya, sehingga garis tepi pada induk mengelilingi seluruh karakter.
- Pengaturan efek di Pengaturan alat kini memiliki Terapkan ke (Layer ini saja · Gabungan dengan anak), sehingga Anda dapat mengubahnya tanpa membuka jendela Efek.

### Pengaturan efek yang dipilih di timeline muncul di atas pengaturan alat
- Memilih efek di timeline kini menampilkan pengaturannya di bagian atas panel Pengaturan alat, sehingga Anda tidak perlu menggulir ke bawah untuk menemukannya.

### Objek animasi tetap tertaut ke dokumen asalnya
- Mengubah gambar atau pivot layer di Menggambar kini langsung tampil pada objek animasi yang diambil dari dokumen itu (tidak perlu menyeretnya lagi). Pivot yang dipindahkan menjaga gambar tetap di tempatnya.
- Mengubah pivot di Animasi juga mengubah pivot layer itu (dokumen yang tidak terbuka dibuka di tab Menggambar; Anda menyimpannya sendiri).

### Ekspor animasi memakai daftar ekspor, seperti di Menggambar
- Jendela Ekspor animasi (Ctrl+E) kini mirip dengan milik Menggambar: daftar ekspor di kiri, format, nama, lokasi, dan animasi di tengah, serta pratinjau yang diputar di kanan.
- Daftar disimpan di file animasi, dan baris yang kotaknya dicentang dibuat ulang setiap kali Anda menyimpan (Ctrl+S).

### Melepaskan timeline animasi ke jendelanya sendiri
- Tombol Lepaskan di ujung kanan bilah pemutaran Animasi memindahkan bilah pemutaran dan timeline ke jendelanya sendiri agar dapat diperbesar (panggung mengambil seluruh panel tengah). Tutup jendela untuk mengembalikannya.

### Pratinjau skin juga di tab Animasi
- Chip skin objek animasi kini membuka menu yang sama dengan chip skin di timeline. Dengan Tampilkan sebagai pratinjau aktif, setiap skin adalah kartu gambar untuk dipilih (keduanya berbagi pengaturan).

### Tombol merespons klik pertama saat daftar drop-down terbuka
- Saat daftar drop-down atau daftar saran nama terbuka, mengklik tombol lain menutup daftar tetapi tidak melakukan hal lain, sehingga perlu klik kedua. Klik kini menutup daftar dan menekan tombol.
- Perbaikan yang sama berlaku untuk balon pengaturan waktu tab Animasi, balon gambar obrolan AI, serta menu tile dan auto-tile di panel tileset.

### Menambahkan gambar dari obrolan AI atau Pikselkan beralih ke tab Menggambar
- Tambahkan sebagai layer baru di obrolan AI dan Terapkan di Pikselkan kini beralih ke tab Menggambar saat tab lain sedang tampil, sehingga mode transformasi untuk gambar yang ditambahkan langsung ada di layar.
- Saat tidak ada yang terbuka, gambar dibuka sebagai dokumen baru di tab Menggambar dengan cara yang sama.

### Nama tag lengkap saat kursor diarahkan di timeline
- Saat nama tag tidak muat di kotaknya pada strip tag timeline, mengarahkan kursor ke tag menampilkan nama lengkapnya dalam tooltip.
- Nama yang muat tidak menampilkan tooltip, dan menekan tag menyembunyikannya sampai mouse bergerak lagi.

### Pemutaran mengulang frame yang dipilih
- Dengan dua atau lebih header frame dipilih di timeline (seret, Shift+klik, atau Ctrl+klik), pemutaran hanya mengulang frame tersebut; frame yang tidak bersebelahan diputar berurutan.
- Tag yang dipilih tetap didahulukan, dengan arah dan pengaturan putar sekalinya. Memilih cel atau layer, atau satu frame, kembali memutar semua frame.
- Mengubah seleksi saat memutar langsung memperbarui perulangan.

### Pengaturan pemutaran pratinjau: putar sekali, jumlah tetap, jeda di akhir
- Panah di samping tombol putar pratinjau membuka pengaturan pemutaran. Defaultnya tetap berulang tanpa henti.
- Putar sekali memutar satu putaran dari frame pertama setiap kali ditekan lalu berhenti; Jumlah tetap memutar sebanyak putaran itu.
- Jeda (ms) di bawah Setelah frame terakhir menampilkan frame terakhir selama itu lebih lama sebelum kembali ke awal. Pengaturan disimpan bersama aplikasi.

## v1.14.165 (2026-12-05)

### Efek skrip dapat memutar dan menskalakan layer objek 3D
- Efek skrip dapat mendeklarasikan `transform(t, ctx, s)` untuk mengubah rotasi, skala, dan posisi layer objek 3D di setiap frame; model digambar ulang dengan pose tersebut sebelum efek lainnya, sehingga objek 3D yang berputar atau berdenyut tidak memerlukan kunci.
- Pada layer lain, efek yang sama memperlakukan gambar sebagai kartu datar: skala X/Y dan rotasi diterapkan di sekitar titik pivot (memutar pada sumbu Y akan memipihkan dan mencerminkannya), sedangkan posisi dan skala Z diabaikan.
- Efek dengan `transform` tidak memerlukan `render`, dan selalu mendapat tag `3d` saat dipublikasikan. Panduan efek AI dan pelengkapan kode sudah mengenali fungsi baru ini.
- Pratinjau efek dengan `transform` (editor efek, kotak efek, paket) memutar anak ayam 3D: anak ayam pratinjau tanpa garis luar cokelatnya, dibuat bulat dan sedalam lebarnya, sehingga sisi-sisinya terlihat saat berputar.

### Pegangan skala dalam mode transformasi
- Transformasi Cel dan Transformasi seluruh layer kini menampilkan pegangan yang sama dengan alat skala di panggung animasi, bukan penanda pusat rotasi: kotak di ujung batang X merah dan batang Y hijau, serta kotak putih di tengah.
- Seret kotak X atau Y untuk menskalakan sumbu itu saja (tahan Shift untuk menskalakan keduanya), atau seret kotak tengah untuk menskalakan secara merata.
- Pindahkan pusat rotasi dengan menyeret kotak tengah sambil menahan Alt; klik dua kali kotak tengah untuk mengatur ulang.

### Mengubah ukuran kanvas layer 3D mempertahankan ukuran objek
- Saat layer objek 3D dipilih, mengubah kotaknya dengan Ukuran Kanvas (Ctrl+Alt+C) kini bekerja seperti pada layer lain.
- Memperbesar atau memperkecil margin saja mempertahankan ukuran piksel dan posisi objek; meregangkan atau mengecilkan gambar juga membuat objek membesar atau mengecil dengan besaran yang sama.
- Sebelumnya, memperbesar kotak membuat model ikut membesar.

### Efek AI selalu tersedia dalam semua bahasa aplikasi
- Saat AI menulis atau mengedit efek, AI kini selalu menambahkan nama, deskripsi, dan label pengaturan dalam semua bahasa aplikasi, tidak hanya bahasa Inggris.
- Efek bawaan, set pena bentuk dan gradien, serta paket resmi di toko aset daring kini menampilkan nama, deskripsi, dan nama pengaturannya dalam semua bahasa aplikasi.
- Saat AI menulis atau memeriksa efek, AI diberi tahu bahasa mana yang masih kurang, dan pemeriksaan akan gagal hingga semua bahasa aplikasi terisi.

### Efek ikuti jalur berfungsi pada layer 3D dan layer bagian
- Pada layer bagian atau layer objek 3D, efek yang membaca layer lain (seperti Ikuti Jalur) kini melihat dan menggambar di seluruh kanvas seperti pada layer biasa, bukan hanya di kotak layer itu sendiri beserta marginnya.

### Inspektur animasi menampilkan nilai lokal atau global
- Grup Posisi, Rotasi, dan Skala/Opasitas di Inspektur Animasi masing-masing memiliki tombol Lokal/Global di bagian atas. Global menampilkan dan mengedit nilai dalam ruang adegan, termasuk posisi, rotasi, skala, dan opasitas induk; Lokal menampilkan nilai relatif terhadap induk seperti sebelumnya.
- Kunci tetap menyimpan nilai relatif terhadap induk. Dengan induk yang diputar, mengedit satu sumbu global dapat ikut mengubah sumbu lokal lainnya.
- Kotak jumlah tambahan dan tombol tambah di samping setiap nilai posisi dan rotasi telah dihapus.

### Animasi baru dimulai tanpa perspektif
- Adegan animasi baru dimulai dengan Perspektif kamera dinonaktifkan, sehingga Z hanya menentukan urutan penggambaran. Aktifkan di grup Adegan.
- Animasi yang tersimpan mempertahankan pengaturan saat disimpan.

### Tombol ekspor mesin game di bilah bawah
- Unity… dan Godot… kini berada di ujung kanan bilah bawah Animasi, bukan di grup inspektur tersendiri.
- Arahkan kursor ke salah satu tombol untuk melihat apa saja yang disertakan dalam ekspor.

### Render ke gambar mempertahankan piksel 1:1
- Animasi baru dirender pada skala 1, sehingga gambar pada skala 1 dihasilkan dengan ukuran piksel aslinya. Skala 4 adalah bawaan sebelumnya.
- Gambar yang tidak diputar akan jatuh tepat pada piksel utuh saat dirender, sehingga gambar yang diletakkan di antara piksel tidak lagi buram atau membuat gambar bertambah satu piksel.
- 'Haluskan tepi' kini nonaktif untuk animasi baru, sehingga gambar hasil render mempertahankan piksel yang tajam tanpa tepi semi-transparan.
