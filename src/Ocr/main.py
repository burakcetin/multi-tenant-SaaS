from io import BytesIO

import pytesseract
from fastapi import FastAPI, File, HTTPException, UploadFile
from PIL import Image, ImageOps, UnidentifiedImageError

# Sadece görseli metne çevirir; alanların (tarih, toplam, seri/sıra, VKN) ayrıştırılması Expense Service'te.
app = FastAPI(title="Receipt OCR")

TARGET_SIZE = 2000


def prepare(data: bytes) -> Image.Image:
    # Telefon fotoğrafının yönü düzeltilir, gri tona çevrilir, küçük görseller büyütülür.
    image = ImageOps.exif_transpose(Image.open(BytesIO(data))).convert("L")
    longest = max(image.size)
    if longest < TARGET_SIZE:
        scale = TARGET_SIZE / longest
        image = image.resize((round(image.width * scale), round(image.height * scale)), Image.Resampling.LANCZOS)
    return ImageOps.autocontrast(image)


# async değil: Tesseract bloklayan bir çağrı, FastAPI bunu thread pool'da çalıştırır.
@app.post("/ocr")
def ocr(file: UploadFile = File(...)):
    try:
        image = prepare(file.file.read())
    except UnidentifiedImageError:
        raise HTTPException(status_code=400, detail="Görsel okunamadı.")

    return {"text": pytesseract.image_to_string(image, lang="tur", config="--psm 6")}


@app.get("/health")
def health():
    return {"status": "ok"}
