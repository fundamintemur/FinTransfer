# FinTransfer — mülakat notları

Kısa soru–cevap. Amaç: projeyi kendi cümlelerinle anlatabilmek.

## 1. Bu proje ne iş yapıyor?

FinTransfer bir finansal işlem uygulaması. Müşteri hesap açar, para yatırır, çeker ve başka hesaba transfer eder. İşlem geçmişi filtrelenir, günlük/haftalık/aylık raporlar alınır. API ASP.NET Core 8 + PostgreSQL, arayüz React.

## 2. Neden çift kayıt (double-entry) kullandınız?

Her para hareketi en az bir muhasebe satırına yazılır: çıkış Debit, giriş Credit. Transferde ikisi birlikte kaydedilir. Böylece “para nereden gitti, nereye geldi?” sorusunun cevabı defterde durur; bakiye ile kayıtlar tutarlı kalır.

## 3. Transfer neden tek bir veritabanı transaction’ı içinde yapılıyor?

Gönderenin bakiyesi azalırken alıcınınki artmalı. İkisi aynı transaction’da; biri hata verirse hepsi geri alınır (rollback). “Para çıktı ama karşıya ulaşmadı” durumu olmaz.

## 4. `FOR UPDATE` satır kilidi neden var?

Aynı hesaba aynı anda iki çekim gelirse, ikisi de eski bakiyeyi görüp “yeterli” diye düşünebilir (race condition). `SELECT … FOR UPDATE` o satırı kilitler; ikinci işlem birincinin bitmesini bekler ve güncel bakiyeyle karar verir. Hesaplar her zaman `Id` sırasıyla kilitlenir ki A→B ve B→A birbirini bekleyip deadlock olmasın.

## 5. Idempotency-Key neden zorunlu?

Ağ gecikmesinde kullanıcı butona tekrar basabilir veya istek iki kez ulaşabilir. Aynı kullanıcı + aynı anahtar ikinci kez gelirse yeni işlem açılmaz, ilk sonuç döner (`Idempotent-Replayed`). Anahtar aynı olup içerik farklıysa 409 verilir. Böylece çift yatırma/transfer önlenir.

## 6. Neden `decimal` / `numeric(18,2)`, neden `float` değil?

`float`/`double` ikili kesir kullanır; `0.1 + 0.2` tam 0.3 olmayabilir. Para için bu kabul edilemez. `decimal` ve PostgreSQL `numeric(18,2)` kuruşa kadar net tutar saklar.

## 7. JWT ile giriş nasıl çalışıyor?

Login/kayıt doğruysa sunucu `Jwt:Key` ile imzalı bir token üretir. İçinde kullanıcı id, e-posta, rol (`Admin`/`Customer`) ve varsa `customerId` vardır. Sonraki isteklerde `Authorization: Bearer …` gider; API imzayı ve süreyi kontrol eder. Şifre veritabanında düz metin değil, `PasswordHasher` (PBKDF2) ile hash’lenir.

## 8. Admin ve Customer rolleri neden ayrı?

Customer yalnız kendi hesaplarını ve işlemlerini görür; başkasının hesabı istenirse 404 döner (hesabın varlığı da sızmaz). Admin müşteri ekler ve hesabı aktif/pasif yapar. Pasif hesaba yatırma, çekme ve transfer kabul edilmez. Böylece yetki sınırlı kalır.

## 9. Min/max tutar filtresi nasıl doğrulanır?

`GET /api/transactions?minAmount=25&maxAmount=50` isteğe bağlıdır; aralık dahildir (25 ve 50 de gelir). Negatif değer veya min > max olursa 400 ve açık bir mesaj döner. Diğer filtreler (tarih, tür, durum) aynı anda çalışmaya devam eder.

## 10. Testler nasıl organize edilmiş?

Birim testler para kuralları, rapor hesabı, JWT’siz yardımcılar içindir ve veritabanı istemez. Entegrasyon testleri gerçek PostgreSQL kullanır; çünkü satır kilidi, trigger ve eşzamanlılık InMemory’de doğru test edilemez. Her çalıştırmada geçici bir veritabanı açılır, sonda silinir. Şu an 40 test yeşil.

## 11. Yetersiz bakiye neden 422 ve “Failed” kayıt olarak duruyor?

İşlem hiç olmamış gibi yok edilmez; deneme tarihçede kalır ve nedeni (`Yetersiz bakiye.` gibi) yazılır. Bakiye değişmez. İstemci 422 görür. Sistem hatasında da benzer bir kayıt tutulmaya çalışılır ama idempotency anahtarı boş bırakılır ki kullanıcı güvenle tekrar denesin.

## 12. Finansal kayıtlar neden silinemez veya güncellenemez?

API’de işlem için PUT/PATCH/DELETE yok. Veritabanında `Transactions` ve `TransactionEntries` üzerindeki trigger’lar UPDATE/DELETE/TRUNCATE’i reddeder. EF `SaveChanges` de aynı korumayı uygular. Amaç: geçmiş değiştirilemesin, denetim izi kalsın.

## 13. Raporlarda transfer neden iki kez sayılmıyor?

Her işlem tek satırdır. İki hesabınız arasındaki transfer giriş/çıkışa değil “iç transfer hacmine” yazılır. Böylece toplam şişmez. Gün sınırları `Europe/Istanbul` saat dilimine göre hesaplanır.

## 14. Global hata yönetimi ne işe yarar?

`ExceptionHandlingMiddleware` tüm hataları yakalar. `ApiException` (doğrulama, 404, 409) olduğu gibi döner. Beklenmeyen hatada istemciye genel bir 500 mesajı gider, ayrıntı yalnız logdadır. İç hata mesajı dışarı sızmaz.
