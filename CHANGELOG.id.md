# Perubahan

File ini adalah terjemahan dari CHANGELOG.md (teks asli berbahasa Inggris) yang menggunakan judul versi yang sama.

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
