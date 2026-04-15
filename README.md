# PricingSystem API

PricingSystem API เป็นระบบต้นแบบสำหรับการคำนวณราคาค่าบริการตามกฎ (Rule-based Engine) ที่มีความยืดหยุ่นสูง รองรับการคำนวณราคาแบบเดี่ยว (Single) และการประมวลผลข้อมูลปริมาณมากในเบื้องหลัง (Bulk Asynchronous Processing) พัฒนาด้วย .NET 8 และ SQLite

---

## 1. ภาพรวมสถาปัตยกรรม (Architectural Overview)

ระบบถูกออกแบบด้วยสถาปัตยกรรมแบบ Modular Monolith ที่เน้นความเรียบง่ายแต่พร้อมขยาย (Scalability) โดยแบ่งส่วนงานหลักดังนี้:

### Rule-based Engine (Strategy Pattern)
หัวใจของระบบอยู่ที่ PricingService ซึ่งทำงานร่วมกับ Rule Handlers หลากหลายประเภทผ่าน Interface IRuleHandler:
- WeightTierHandler: คำนวณค่าธรรมเนียมตามช่วงน้ำหนัก
- RemoteZoneSurchargeHandler: บวกเพิ่มค่าธรรมเนียมตามรหัสพื้นที่ (Zone Codes)
- TimeWindowPromotionHandler: ส่วนลดตามช่วงเวลาหรือวันที่ (Flash Sale)
- SupportedZoneHandler: พื้นที่ปกติที่ไม่มีค่าธรรมเนียม (Standard Zones)

### Bulk Processing (Queue & Worker)
สำหรับการประมวลผลข้อมูลปริมาณมาก ระบบจะใช้คิวทำงานเบื้องหลัง:
1. BulkJobQueue: รับงานเข้าคิวและคืน job_id ทันที
2. BulkPricingWorker: Background Service ที่คอยประมวลผลงานจากคิว

---

## 2. คู่มือการตั้งค่า (Setup Guide)

### สิ่งที่ต้องมี (Prerequisites)
- .NET 8.0 SDK (กรณีรันแบบปกติ)
- Docker Desktop (กรณีรันผ่าน Docker)

### ขั้นตอนการรันโปรเจกต์
#### **ทางเลือกที่ 1: รันด้วย .NET SDK (ข้อมูลคงเดิม)**
1. เข้าสู่โฟลเดอร์โปรเจกต์: `cd PricingSystem`
2. รันแอปพลิเคชัน: `dotnet run`

#### **ทางเลือกที่ 2: รันด้วย Docker (ข้อมูลสะอาดทุกครั้ง - Fresh Start)**
1. รันด้วย Docker Compose: `docker-compose up --build`
   *เมื่อปิด Container ข้อมูลในฐานข้อมูล SQLite จะถูกลบทิ้งทั้งหมด เหมาะสำหรับการทดสอบแบบสะอาด*

---

## 3. คู่มือการใช้งาน API (API Documentation)

### 3.1 การคำนวณราคา (Pricing)

#### 1. คำนวณราคา 1 รายการ (Single Quote)
`POST /quotes/price`
```bash
curl -X POST "http://localhost:5107/quotes/price" \
  -H "Content-Type: application/json" \
  -d '{ "destinationZone": "Bangkok", "weightKg": 3.5 }'
```

#### 2. คำนวณราคาแบบกลุ่ม (Bulk Quote)
`POST /quotes/bulk`
```bash
curl -X POST "http://localhost:5107/quotes/bulk" \
  -H "Content-Type: application/json" \
  -d '[{"destinationZone":"Bangkok", "weightKg":2}, {"destinationZone":"Phuket", "weightKg":5}]'
```

#### 3. ตรวจสอบสถานะงาน Bulk
`GET /jobs/{job_id}`

---

### 3.2 การจัดการกฎ (Rule Management)

| RuleType | ชื่อประเภท | รายละเอียด Config |
| :--- | :--- | :--- |
| **1** | TimeWindowPromotion | discountAmount, startHourInclusive, endHourExclusive |
| **2** | RemoteZoneSurcharge | zoneCodes (Array), surchargeAmount |
| **3** | WeightTier | minWeightKg, maxWeightKg, feeAmount |
| **4** | SupportedZone | zoneCodes (Array) - สำหรับพื้นที่ปกติ |

#### ตัวอย่างการสร้างกฎแต่ละประเภท (Rule Creation Examples)

##### 1. กฎโปรโมชั่น (TimeWindowPromotion)
```bash
curl -X POST "http://localhost:5107/rules" -H "Content-Type: application/json" -d '{
  "name": "Midday Sale", "ruleType": 1, "priority": 100, "isActive": true,
  "config": { "discountAmount": 20, "startHourInclusive": 10, "endHourExclusive": 12 }
}'
```

##### 2. กฎพื้นที่พิเศษ (RemoteZoneSurcharge)
```bash
curl -X POST "http://localhost:5107/rules" -H "Content-Type: application/json" -d '{
  "name": "Remote Area Fee", "ruleType": 2, "priority": 50, "isActive": true,
  "config": { "zoneCodes": ["Phuket", "Samui"], "surchargeAmount": 150 }
}'
```

##### 3. กฎช่วงน้ำหนัก (WeightTier)
```bash
curl -X POST "http://localhost:5107/rules" -H "Content-Type: application/json" -d '{
  "name": "Heavy Weight Fee", "ruleType": 3, "priority": 20, "isActive": true,
  "config": { "minWeightKg": 10, "maxWeightKg": 50, "feeAmount": 100 }
}'
```

##### 4. กฎพื้นที่มาตรฐาน (SupportedZone)
```bash
curl -X POST "http://localhost:5107/rules" -H "Content-Type: application/json" -d '{
  "name": "Bangkok Area", "ruleType": 4, "priority": 10, "isActive": true,
  "config": { "zoneCodes": ["Bangkok", "Nonthaburi"] }
}'
```

---

## 4. การทดสอบ (Testing)
- รันการทดสอบทั้งหมด: `dotnet test`
- Swagger UI: `http://localhost:5107/swagger`
- Health Check: `http://localhost:5107/health`
