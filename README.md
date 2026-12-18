# Paint Roller

Projeyi Unity **6.4.0 (6000.4.0f1)** ile açın. Tek derleme sahnesi [Paint Puzzle](Assets/PaintPuzzle/PaintPuzzle.unity). Editörde **Tools → Paint Puzzle → Open puzzle** komutuyla sahneyi açıp Play tuşuna basın.

## Paint Puzzle

30 bölümlük Rotate Carve bulmacasında rulolara dokunarak altlarındaki açık renkli kapsülleri boyayın. Bir engele çarpan rulo geri seker ve sonraki dokunuşta ters yöne döner. Buz, zincir, tek yön ve çok kollu ruloların kuralları korunur. Bir bölümde tüm rulolar aynı renkle boyar. Duraklatma menüsünden ipucu alabilir, bölümü baştan başlatabilir veya sesi kapatabilirsiniz.

[Sesli oynanış videosu](Recovery/PaintPuzzle.mp4) ilk bölümde iki rulonun birlikte boyamasını ve bitiş dalgasını gösterir. Kapsüllerin altında ayrı bir platform yoktur. Kapsüller kolun hızına göre yana açılır ve komşularına hareket aktarır. `Assets/PaintPuzzle/Scripts/CapsuleBed.cs` içindeki `Sample` açılma mesafesini, `Couple` komşu kapsüllerin etkisini, `Step` ise toparlanma hızını belirler. Boya sayacı yalnızca ilk teması sayar.

`PaintField.FlowDelay` rulo başından göbeğe kadar renk geçişini en fazla 75 ms geciktirir. `Capsule.shader` boyayı tepeden yanlara yayar. Kapsüller hafifçe sıkışır, yükselir ve toparlanır. Islak parlaklık 0,44 saniyede söner. `InkBeads.cs` farklı boyutlarda yüzeye geri düşen damlaları 144 elemanlı bir havuzda tutar. `CarveSound.cs` yeni boya için yükselen damla seslerini ve dönüş sırasında duyulan fırça sesini üretir. Bölüm sonunda merkezden dışa yayılan dalgaya dört nota eşlik eder.

Ortografik kamera zemine 50° açıyla bakar. Kapsül sıraları oyun alanına göre 31° çapraz uzanır. Kapsüller 30 birim yüksekliğindedir ve merkezleri arasındaki mesafe 11,6 birimdir. `CapsuleBed.cs` içindeki `Across` sıra yönünü, `Pitch` aralığı belirler. `Capsule.shader` her kapsülün kenarını bakış açısına göre gölgelendirir. **Paint Puzzle → Rotate Carve Game → Camera Tilt** ile açıyı Play Mode sırasında değiştirebilirsiniz. 90° tam tepeden bakar. Tahta dikey ekranda yukarıdan aşağıya, [yatay ekranda](Recovery/PaintPuzzle-Landscape.png) soldan sağa uzanır. Kamera tüm dönüş alanlarını ekranın güvenli alanına sığdırır ve kombo sırasında sabit kalır. Editörde **Paint Puzzle → Rotate Carve Game → Start Level** ile başlangıç bölümünü seçebilirsiniz. Oyuncu sürümünde ilerleme `PaintPuzzle.Campaign` anahtarında tutulur.

**Tools → Paint Puzzle → Check puzzles** kamera ayarlarını ve bulmaca kurallarını denetler. [Play Mode sonuçları](Recovery/PaintPuzzle-Checks.txt) ve [1. bölüm](Recovery/PaintPuzzle.png) ile [30. bölüm](Recovery/PaintPuzzle-30.png) görüntüleri Recovery klasöründedir. Unity 6 geçişinden önceki Assets, Packages, ProjectSettings ve README dosyaları `Recovery/Before-Unity6.zip` içindedir.

## Kurtarma arşivi

Eski 111 bölüm projeden kaldırıldı. Bu bölümlerin prefabları ve meta dosyaları geçiş öncesi ZIP yedeğinde saklanıyor. Eski menü, yükleme sahnesi ve bunların kontrol aracı `Recovery/LegacyScenes` klasörüne taşındı. Yeni oyundaki 30 bölüm `Assets/PaintPuzzle/Scripts/Campaign.cs` içinde tanımlı.

- İki özgün WebGL dosyası kök dizinde duruyor. Oyun, Play Mode sırasında bu dosyalara ihtiyaç duymaz.
- `Recovery/Assembly-CSharp.txt` alanları, metot imzalarını ve adresleri içerir. `Recovery/Wasm` içinde seçilen 35 metodun okunabilir ara gösterimi bulunur. Otomatik eşleştirilen adlar, özellikle ortak generic metotlarda, hatalı olabilir.
- `Recovery/Reference.zip` ham sınıf iskeletlerini, IL2CPP dökümlerini, derlemeden çıkan shader özelliklerini ve kaynak ses verilerini saklar. Bu arşivi Assets dışında tutun. Dökümlerdeki boş metot gövdeleri yalnızca inceleme amaçlıdır.

### Kurtarma sınırları

WebGL derlemesi Unity 2022.3.19f1 ile üretilmiş. İlk kurtarma testleri Unity 2022.3.62f3 ile yapıldı. Unity ilk açılışta Library klasörünü oluşturur. Test kopyasında bu klasör yaklaşık 2,3 GB yer kapladı.

Sahneler, prefablar, modeller, malzemeler, görseller, animasyonlar ve sesler derlemeden çıkarıldı. Dört ses WAV biçimine çevrildi. C# oynanış mantığı, WebAssembly ve IL2CPP bilgilerinden yeniden yazıldı. BoingKit bitki tepkileri, su ve parçacık shader'ları yaklaşık olarak yeniden oluşturuldu. Bölüm ızgaraları prefablarda hazır olduğundan eski üretim aracı yeniden yazılmadı. Reklam ayarları korundu, GameDistribution ve Vungle entegrasyonları çalışmıyor. WebGL çıktısı alınmadı.

Eski oyunun kurtarma testleri `Recovery/Checks.txt` ve `Recovery/TapCheck.txt` dosyalarında kayıtlıdır.
