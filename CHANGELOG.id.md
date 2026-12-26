# Perubahan

File ini adalah terjemahan dari CHANGELOG.md (teks asli berbahasa Inggris) yang menggunakan judul versi yang sama.

## v1.14.175-beta.1 (2026-12-26)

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
