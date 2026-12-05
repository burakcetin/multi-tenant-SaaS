using Expenses.Application.Receipts;
using Expenses.Domain.Entities;

namespace Expenses.UnitTests;

// Metinler, src/Web/public/samples altındaki örnek fişlerin OCR servisindeki (Tesseract) gerçek çıktısıdır.
public class ReceiptTextParserTests
{
    private const string CashRegisterReceipt = """
ÖRNEK İŞLETME
DEMİRCİKARA MAH. 1431 SOK. NO:12
0242 311 41 21
ANTALYA
TARİH : 07.05.2019 SAAT : 12:30
SATIŞ NO :2 SATIŞ : NAKİT
KASİYER (O: AHMET
69236555 (1 ADET X 15,00)
ÖRNEK ÜRÜN | 15,00
48640991 (1 ADET X 5,75)
ÖRNEK ÜRÜN 2 5,75
8691573002575 (2 ADET X 12,00)
ÖRNEK ÜRÜN 3 24,00
8691728000108 (1 ADET X 19,95)
ÖRNEK ÜRÜN 4 19,95
8693891805254 (3 ADET X 8,50)
ÖRNEK ÜRÜN 5 29,90
ALINAN PARA 100,00
PARA ÜSTÜ 9,80
GENEL TOPLAM 90,20
KDV FİŞİ DEĞİLDİR
""";

    private const string MarketReceipt = """
ric.A-?
ŞOK MARKETLER EMİR
13462 MAMAK GANZE ÖZ!
SAHİNTEPE MH 637. 9K
NO 2
MAMAK ANKARA
8140131899
ANADOLU KURUMLAR V.D
ARİH : 01/02/2024

SAAT : 20:51:41
i FİŞ NO : 0259
4 OZMO FUN FİGÜRLÜ236 &01 O *13,50
i 7-24 NAMET DANA MACA X01 *27,90
i  OZMO FUN FİGÜRLÜ 236 04 *13,50
1,033Kg X 99,00
TADPİ PİLİÇ BAGET KG 01 *102,27
| FINISH OUANTUM ÖZEL | 29 *299,00
25TLFINISH110TL *149,00-
i FINISH OUANTUM ÖZEL © Xp *259,00
| OSTLFINISKMZ0TL *149,00.
iç ARKO DEĞERLİ YAĞLAR &2p *104,50
25TLARKOSOTL *54 59.
ALIŞVERİŞ POŞETİ 48. 420 sg >

TOPKDV *46,69
© TOPLAM “427,43
i a ş—şğ we; —-- - .
""";

    private const string PrintedReceipt = """
TÜRKİYE Mükelel Kaşesi
f ESNAF VE
SANATKARLARI
“e” KONFEDERASYONU
ç pL/ A Seri : IH
3 İn)... . 265989
PERAKENDE | N2XJ3 ,
SATIŞ FİŞİ — Tarf(/ Y2l6
mel e © ii
İn | |
— eş ve las ——
|
b Ez > 3) bim >< YAN Pp
— e A 0.
bu Parakanan Satış Fiy Mlye Bakanlığın 215 Seni Moli Gel Vergisi Gerci Tebliği We 21 52 168 görü ve Ab233 kap
gey ve SÖZE say Esnaf ve Sunar Meni Kuruşa Kanunu) madeni gereğince Tüy Esnaf ve Sarar
(0) may mma
Basım Yeri: Türkiye Esnaf ve Sanatkârları Konfederasyonu taralından bastınlmştır 2014
Tunus Cad. No: 4 06530 Bakanlıklar ; ANKARA
""";

    private const string PrintedReceiptPhoto = """
5 3 7
e em 0 Çİ
| ie” KONSEDERASYONU
y ©» VA Seri * ABD
(İĞ) ... 880780
NDE NO 8
e MIŞ FİŞİ 06 Tarih: 7D 03 L024,
MR
Mİ la
e m
Bayrampaşa VU 0S10a0n Sab
© EEE) 4
NN
e e | ve ij
""";

    [Fact]
    public void CashRegisterReceipt_ReadsDateAndGrandTotal()
    {
        var fields = ReceiptTextParser.Parse(CashRegisterReceipt);

        Assert.Equal(new DateOnly(2019, 5, 7), fields.Date);
        Assert.Equal(90.20m, fields.Total);
        // Seri/sıra ve VKN yok: mükerrer kontrolü yapılamaz.
        Assert.Null(fields.DuplicateKey);
    }

    [Fact]
    public void MarketReceipt_ReadsTaxNoAndReceiptNo_IgnoresVatTotal()
    {
        var fields = ReceiptTextParser.Parse(MarketReceipt);

        Assert.Equal(new DateOnly(2024, 2, 1), fields.Date);
        Assert.Equal(427.43m, fields.Total); // Fişte 427,42; OCR son haneyi hatalı okuyor, kullanıcı formda düzeltir.
        Assert.Equal("8140131899", fields.TaxNo);
        Assert.Equal("0259", fields.Number);
        Assert.Equal("TX:8140131899:2024-02-01:0259", fields.DuplicateKey);
    }

    [Theory]
    [InlineData(nameof(PrintedReceipt), "IH", "265989")]
    [InlineData(nameof(PrintedReceiptPhoto), "ABD", "880780")]
    public void PrintedReceipt_ReadsSerialAndNumber(string sample, string serial, string number)
    {
        var text = sample == nameof(PrintedReceipt) ? PrintedReceipt : PrintedReceiptPhoto;

        var fields = ReceiptTextParser.Parse(text);

        Assert.Equal(serial, fields.Serial);
        Assert.Equal(number, fields.Number);
        Assert.Equal($"SN:{serial}-{number}", fields.DuplicateKey);
    }

    [Fact]
    public void LabeledValues_AreParsed()
    {
        var fields = ReceiptTextParser.Parse("""
            VKN: 1234567890
            TARİH: 03-12-2026  FİŞ NO: 0042
            ARA TOPLAM 1.000,00
            KDV TOPLAM 200,00
            GENEL TOPLAM *1.200,00
            """);

        Assert.Equal("1234567890", fields.TaxNo);
        Assert.Equal(new DateOnly(2026, 12, 3), fields.Date);
        Assert.Equal("0042", fields.Number);
        Assert.Equal(1200m, fields.Total);
    }

    [Fact]
    public void UnreadableText_ReturnsEmptyFields()
    {
        Assert.Equal(ReceiptFields.Empty, ReceiptTextParser.Parse("~~ ?? ~~"));
    }
}
