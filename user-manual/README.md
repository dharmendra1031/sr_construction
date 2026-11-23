# SR Construction — User Manual (Easy Hinglish)

**Version:** Corrected V4.0 · **Dated:** 23 November 2026 · **Source:** `development` branch

> GitHub-readable text edition converted from `SR_Construction_User_Manual_Corrected_v4.docx`. Covers all 32 screens, example workflows, permissions and troubleshooting. The original Word/PDF layout and reference illustrations are not included here.

---

**SR CONSTRUCTION**

**User Manual**

Easy Hinglish \| Exact Screen & Button Names

GitHub text edition of the corrected V4 user manual. The Word/PDF illustrations are not included in this repository file.

| **WHAT YOU WILL LEARN** 32 screens explained • 5 real workflows • Which field to fill • What happens after Save • Role-wise permission • Quick troubleshooting |
|----------------------------------------------------------------------------------------------------------------------------------------------------------------|

**Version 4.0 \| 23 November 2026**

Source: sr_construction / development branch \| Roles: Admin, ProjectManager, StoreKeeper, Accountant, Viewer

# 01 \| Start here: software kaise use karein

Software mein jo screen aur button English mein likha hai, manual mein bhi wahi English naam rakha hai. Instructions simple Hinglish mein hain.

## Login aur navigation

> **1.** Browser mein SR Construction open karein.
>
> **2.** Email + Password bhar kar Sign in click karein.
>
> **3.** Left sidebar se Projects, Inventory, Purchase, Sales & Billing, ya Accounts kholein.
>
> **4.** Jahan Project filter ho, pehle correct project select karein.

## Common buttons: ek baar samajh lein

| **Button / status**        | **Meaning**                                            |
|----------------------------|--------------------------------------------------------|
| New / Add / Record         | Naya master ya transaction form open hota hai          |
| View                       | Record detail, status aur available next actions       |
| Edit                       | Existing editable master record ko update karna        |
| Save record                | Form submit; action ke hisab se Draft ya final posting |
| Cancel                     | Entry save kiye bina form close karna                  |
| Export filtered CSV        | Selected filters ki list download karna                |
| Draft                      | Saved hai, lekin final receipt/issue abhi nahi hui     |
| Received / Issued / Posted | Relevant business operation final ho chuka             |

## Save se pehle 6 checks

**Project/Site • Supplier/Customer • Material + Unit • Quantity • Amount/Date • Reference**

| **SECURITY** Browser refresh hone par dobara sign in karna pad sakta hai. Password share na karein. Financial posting ko sample/test ke bina practice na karein. |
|------------------------------------------------------------------------------------------------------------------------------------------------------------------|

## Manual ke illustrations kaise padhein

Is GitHub edition mein instructions text-only hain. PDF/Word illustrations reconstructed references hain, live screenshots nahi; actual fields aur permissions ke liye running UI authoritative hai.

# 02 \| Kaam ka best order

Sabse pahle masters, uske baad transactions, phir reports. Ek simple working sequence:

## A. Project setup

Projects \> New project → Construction Sites \> Add site → Material Groups / Subgroups / Categories / Units → Material / Item Master \> Add material

## B. Site stock

Opening Stock (sirf old stock ke liye) ya Purchase Invoices \> Receive all materials → Site Material Issues \> New material issue → Stock Valuation mein balance verify

## C. Purchase & supplier

Supplier Management \> Add supplier → Purchase Invoices \> New draft invoice → Goods Receive all materials → Purchase Payments \> Record payment; zarurat par Fund from account

## D. Customer billing

Customer Management \> Add customer → Sales Invoices / RA Bills \> New RA draft → Admin Issue RA bill → Customer Receipts \> Record receipt; Sales History check

## E. Finance & reports

Cash / Bank Account masters → Internal Transfers, Customer Ledger, Supplier Ledger → Bank Reconciliation; GST/TDS sirf verify karke → Outstanding Report aur Day Book

| **IMPORTANT DIFFERENCE** Purchase Draft stock nahi badhata. Receive all materials stock add karta hai. Supplier Payment record karna aur Cash/Bank se fund karna alag steps hain. |
|-----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|

# 03 \| Roles: kaun kya kar sakta hai?

| **Role**       | **Use cases / allowed actions**                                                                          |
|----------------|----------------------------------------------------------------------------------------------------------|
| Admin          | All approved masters + stock posting + purchase return + RA issue + credit notes + financial corrections |
| ProjectManager | Projects/Sites edit, Material master edit, RA measurement draft; final RA Issue Admin karta hai          |
| StoreKeeper    | Material master, Opening Stock, Stock Adjustment, Site Material Issue, Purchase Receive                  |
| Accountant     | Supplier/Customer, Purchase Draft, Supplier Payment/Funding, Customer Receipt, Cash/Bank; Tax preview    |
| Viewer         | Permitted records/reports view only; posting nahi                                                        |

Exact access server-side check hota hai. Button dikhne/na dikhne par bhi server final authority hai.

## Terms ki short dictionary

| **Term**          | **Meaning**                                                          |
|-------------------|----------------------------------------------------------------------|
| Book stock        | Software ke hisaab se available stock; manually type nahi karte      |
| Issue quantity    | Site work ke liye kitna material nikala                              |
| Work front        | Site par kahan/kis kaam ke liye material issue hua                   |
| Received by       | Material kis staff/worker ko hand over hua                           |
| Physical quantity | Manual counting ke baad actual quantity                              |
| RA Bill           | Construction work measurement ke against issued bill                 |
| Outstanding       | Customer se lena / supplier ko dena baaki amount                     |
| Funding           | Recorded supplier payment ko company Cash/Bank account se link karna |
| Reconciliation    | Book movement ko bank statement line se match karna                  |

# 04 \| Practical example: Site Material Issue

**Situation: TP Nagar site par 9 KUNTAL material hai. Column Casting ke kaam ke liye 2 KUNTAL dene hain.**

## Follow these steps

> **1.** Inventory \> Site Material Issues \> New material issue
>
> **2.** Construction site: rohan flat / tp nagar; Material: SA0001
>
> **3.** Book stock = 9 KUNTAL (system display; user input nahi)
>
> **4.** Issue quantity = 2
>
> **5.** Work front = Column Casting; Received by = Raj
>
> **6.** Remaining = 7 KUNTAL preview ke baad Save record

| **RESULT** Stock 9 - 2 = 7 KUNTAL, agar beech mein koi aur posting na ho. Galat site/material select hua to posting ko simply edit nahi kar sakte. |
|----------------------------------------------------------------------------------------------------------------------------------------------------|

# 05 \| Practical example: Purchase to Stock to Payment

| **Stage**   | **User action**                                       | **Business impact**                       |
|-------------|-------------------------------------------------------|-------------------------------------------|
| 1\. Draft   | Purchase Invoices \> New draft invoice \> Save record | Stock: no change; Payable: no change      |
| 2\. Receive | Draft View \> Receive all materials                   | Site stock +Qty; Supplier payable created |
| 3\. Payment | Purchase Payments \> Record payment                   | Supplier outstanding reduces              |
| 4\. Funding | Payment View \> Fund from account                     | Cash/Bank book balance reduces            |
| 5\. Review  | Supplier Outstanding / Ledger / Bank Reconciliation   | Balances and external matching verified   |

Example: Cement 25 BAG × Rs 340 = Rs 8,500. Goods received; then Rs 3,000 supplier payment.

Outstanding after payment: Rs 5,500 (assuming no returns/TDS/other changes). Cash/Bank book sirf funding ke baad debit hota hai.

| **AVOID THIS MISTAKE** Save record par Draft banne ko physical delivery mat samjhein. Payment record ho gaya = bank transfer executed, aisa bhi nahi hai. |
|-----------------------------------------------------------------------------------------------------------------------------------------------------------|

# 06 \| Practical example: RA Billing & Collection

| **Step** | **What to do**                                       | **Result**                                   |
|----------|------------------------------------------------------|----------------------------------------------|
| 1        | Sales Invoices / RA Bills \> New RA draft            | Measurement draft, no receivable             |
| 2        | Project, Period, work Qty and Rate fill, Save record | Draft amount saved                           |
| 3        | Admin \> View \> Issue RA bill \> Customer select    | Issued bill; customer receivable             |
| 4        | Customer Receipts \> Record receipt                  | Receivable reduces; selected account updated |
| 5        | Sales History / Customer Ledger                      | Credited, collected, balance verified        |

Example: Plastering 40 SQM × Rs 500 = Rs 20,000. Customer ne Rs 8,000 pay kiye, to Rs 12,000 due (without other credits).

| **PERMISSIONS** ProjectManager RA Draft bana sakta hai. Final Issue RA bill action Admin ko available hai. Issued amount ko silently edit nahi karna chahiye. |
|---------------------------------------------------------------------------------------------------------------------------------------------------------------|

# 07 \| Screen index

Neeche kisi screen naam par click karke uske guide par ja sakte hain.

**WORKSPACE**

> [01 Overview](#screen-01-overview) Page 07
>
> [02 Projects](#screen-02-projects) Page 07
>
> [03 Construction Sites](#screen-03-construction-sites) Page 08

**INVENTORY**

> [04 Material / Item Master](#screen-04-material-item-master) Page 09
>
> [05 Material Groups](#screen-05-material-groups) Page 09
>
> [06 Material Subgroups](#screen-06-material-subgroups) Page 10
>
> [07 Material Categories](#screen-07-material-categories) Page 11
>
> [08 Material Units](#screen-08-material-units) Page 11
>
> [09 Opening Stock](#screen-09-opening-stock) Page 12
>
> [10 Stock Adjustment](#screen-10-stock-adjustment) Page 13
>
> [11 Stock Valuation](#screen-11-stock-valuation) Page 13
>
> [12 Site Material Issues](#screen-12-site-material-issues) Page 14

**PURCHASE**

> [13 Supplier Management](#screen-13-supplier-management) Page 15
>
> [14 Purchase Invoices](#screen-14-purchase-invoices) Page 15
>
> [15 Purchase Returns](#screen-15-purchase-returns) Page 16
>
> [16 Purchase Payments](#screen-16-purchase-payments) Page 17
>
> [17 Supplier Outstanding](#screen-17-supplier-outstanding) Page 17
>
> [18 Purchase History](#screen-18-purchase-history) Page 18

**SALES & BILLING**

> [19 Customer Management](#screen-19-customer-management) Page 19
>
> [20 Sales Invoices / RA Bills](#screen-20-sales-invoices-ra-bills) Page 19
>
> [21 Credit Notes](#screen-21-credit-notes) Page 20
>
> [22 Sales History](#screen-22-sales-history) Page 21
>
> [23 Customer Receipts](#screen-23-customer-receipts) Page 21

**ACCOUNTS**

> [24 Cash Account](#screen-24-cash-account) Page 22
>
> [25 Bank Account](#screen-25-bank-account) Page 23
>
> [26 Bank Reconciliation](#screen-26-bank-reconciliation) Page 23
>
> [27 GST / TDS Register](#screen-27-gst-tds-register) Page 24
>
> [28 Internal Transfers](#screen-28-internal-transfers) Page 25
>
> [29 Customer Ledger](#screen-29-customer-ledger) Page 25
>
> [30 Supplier Ledger](#screen-30-supplier-ledger) Page 26
>
> [31 Day Book](#screen-31-day-book) Page 27
>
> [32 Outstanding Report](#screen-32-outstanding-report) Page 27

## SCREEN 01 \| Overview

WORKSPACE • Open: Workspace \> Overview

**Purpose:** Software ka main menu. Yahin se Project, Stock, Purchase, Billing aur Accounts screens khulti hain.

> **1.** Sign in ke baad left menu mein apna section dekhein.
>
> **2.** Projects ya Inventory jaise screen naam par click karein.
>
> **3.** Jahan Project filter ho, wahan sahi project select karein.

**Example:** Material ki quantity dekhni hai? Inventory \> Stock Valuation kholiye.

**After action:** Is screen se koi stock ya payment entry save nahi hoti.

**Check:** Overview navigation screen hai. Isse stock/payments create nahi hote; left sidebar mein bhi same screens milti hain.

**Access: Read: signed-in staff \| Write: none**

## SCREEN 02 \| Projects

WORKSPACE • Open: Workspace \> Projects • New: New project

**Purpose:** Har construction contract ka alag record banane ke liye.

> **1.** Projects screen kholkar New project click karein.
>
> **2.** Project code, Project name, Client, Location aur Project manager bharein.
>
> **3.** Contract value aur Progress (%) bharkar Save record click karein.
>
> **4.** Baad mein View se project check karein; zarurat par Edit karein.

**Example:** Code ROHAN-FLAT, Name Rohan Flat, Client Rohan, Value Rs 1 crore.

**After action:** Project list mein naya project dikhega. Isi ke andar sites banengi.

**Check:** Duplicate Project code mat dein; inactive project par new work blocked ho sakta hai.

**Access: View: signed-in staff \| Add/Edit: Admin, ProjectManager**

## SCREEN 03 \| Construction Sites

WORKSPACE • Open: Workspace \> Construction Sites • New: Add site

**Purpose:** Ek project ke andar site, block ya location ka record rakhne ke liye.

> **1.** Construction Sites kholein, sahi Project select karein.
>
> **2.** Add site click karein; Site code, Site name aur Address bharein.
>
> **3.** Site in-charge aur Current stage set karke Save record karein.
>
> **4.** View se site detail, ya View site stock se stock dekhein.

**Example:** Rohan Flat project mein site TP Nagar, stage Foundation.

**After action:** Stock aur purchase entries is specific Site se link hongi.

**Check:** Site select karte waqt dusre project ki site na chun lein.

**Access: View: signed-in staff \| Add/Edit: Admin, ProjectManager**

## SCREEN 04 \| Material / Item Master

INVENTORY • Open: Inventory \> Material / Item Master • New: Add material

**Purpose:** Cement, sand, steel jaise material ka master record banane ke liye.

> **1.** Material / Item Master mein Add material click karein.
>
> **2.** Material code aur Description bharein.
>
> **3.** Group \> Subgroup \> Category aur Unit select karein.
>
> **4.** Standard rate, Reorder level bharkar Save karein.

**Example:** CEMENT-43, Cement OPC 43, Unit BAG, Reorder level 20.

**After action:** Material Purchase, Opening Stock aur Site Issues mein select hoga.

**Check:** Material Master mein quantity nahi daali jaati; stock entry alag se hoti hai.

**Access: View: signed-in staff \| Add/Edit: Admin, ProjectManager, StoreKeeper**

## SCREEN 05 \| Material Groups

INVENTORY • Open: Inventory \> Material Groups • New: Add group

**Purpose:** Materials ko bade groups mein rakhne ke liye.

> **1.** Material Groups kholein aur Add group click karein.
>
> **2.** Code aur Name bharein.
>
> **3.** Save karein; list se group verify karein.

**Example:** Code CIV, Name Civil Materials.

**After action:** New group, Subgroup banate waqt Parent Group mein milega.

**Check:** Same naam/code ke duplicate groups banane se bachein.

**Access: View: signed-in staff \| Manage: Admin, ProjectManager**

## SCREEN 06 \| Material Subgroups

INVENTORY • Open: Inventory \> Material Subgroups • New: Add subgroup

**Purpose:** Ek Group ke andar chhota classification banane ke liye.

> **1.** Material Subgroups mein Add subgroup click karein.
>
> **2.** Parent Group select karein.
>
> **3.** Code, Name bharkar Save karein.
>
> **4.** Group filter se result check karein.

**Example:** Group Civil Materials \> Subgroup Binding Materials.

**After action:** Ye Subgroup Category master mein available hoga.

**Check:** Galat Parent Group select karne par material galat category mein ja sakta hai.

**Access: View: signed-in staff \| Manage: Admin, ProjectManager**

## SCREEN 07 \| Material Categories

INVENTORY • Open: Inventory \> Material Categories • New: Add category

**Purpose:** Material ko final category assign karne ke liye.

> **1.** Material Categories kholein.
>
> **2.** Add category par Parent Subgroup select karein.
>
> **3.** Category Code aur Name bharkar Save karein.

**Example:** Civil \> Binding Materials \> Cement.

**After action:** Category Material Master ke dropdown mein milegi.

**Check:** Category ka parent chain Group/Subgroup ke saath match hona chahiye.

**Access: View: signed-in staff \| Manage: Admin, ProjectManager**

## SCREEN 08 \| Material Units

INVENTORY • Open: Inventory \> Material Units • New: Add unit

**Purpose:** Material kis unit mein count hoga: BAG, KG, PCS, KUNTAL.

> **1.** Material Units mein Add unit click karein.
>
> **2.** Unit Code, Name, Symbol aur Unit type bharein.
>
> **3.** Save karke Material Master mein us unit ko select karein.

**Example:** Code BAG, Name Bag, Symbol BAG.

**After action:** Material quantity isi unit mein maintain hogi.

**Check:** Unit conversion auto nahi hota. BAG, KG, KUNTAL ko bina policy ke mix mat karein.

**Access: View: signed-in staff \| Manage: Admin, ProjectManager**

## SCREEN 09 \| Opening Stock

INVENTORY • Open: Inventory \> Opening Stock • New: New opening entry

**Purpose:** Site par pehle se pada hua material system mein pehli baar daalne ke liye.

> **1.** Opening Stock \> New opening entry kholein.
>
> **2.** Construction site aur Material select karein.
>
> **3.** Opening quantity aur Unit cost (Rs) bharein; total value preview check karein.
>
> **4.** Save record se opening stock post karein.

**Example:** Rohan Flat / TP Nagar mein 100 BAG cement, Rs 350 per bag.

**After action:** Opening stock aur initial stock value add ho jayegi.

**Check:** Same Site + Material ka Opening Stock sirf ek baar post ho sakta hai. Existing quantities ko dobara opening na karein.

**Access: View: signed-in staff \| Post: Admin, StoreKeeper**

## SCREEN 10 \| Stock Adjustment

INVENTORY • Open: Inventory \> Stock Adjustment • New: New adjustment

**Purpose:** System stock aur physical counting mein difference sahi karne ke liye.

> **1.** Stock Adjustment \> New adjustment click karein.
>
> **2.** Site aur Material select karke Book stock dekhein.
>
> **3.** Site par gini hui Verified physical quantity bharein.
>
> **4.** Adjustment reason likhein, variance check karke Save karein.

**Example:** Book stock 20 BAG, actual count 18 BAG; reason = damaged bags.

**After action:** System 2 BAG ka minus adjustment post karega.

**Check:** Andaze se physical quantity mat bharein; count verify karein.

**Access: View: signed-in staff \| Post: Admin, StoreKeeper**

## SCREEN 11 \| Stock Valuation

INVENTORY • Open: Inventory \> Stock Valuation

**Purpose:** Kis site par kitna material bacha hai aur estimated value kya hai, ye dekhne ke liye.

> **1.** Stock Valuation kholein.
>
> **2.** Project, Site aur Material filters lagayein.
>
> **3.** On-hand qty, Stock level, Average cost aur Stock value dekhein.
>
> **4.** Puri filtered list ka total chahiye to Total across filtered pages click karein.

**Example:** Site TP Nagar, Cement, on-hand 80 BAG dikh raha hai.

**After action:** Ye read-only report hai; is page par stock edit nahi hota.

**Check:** Visible stock value sirf current page ka subtotal ho sakta hai.

**Access: View: signed-in staff \| Write: none**

## SCREEN 12 \| Site Material Issues

INVENTORY • Open: Inventory \> Site Material Issues • New: New material issue

**Purpose:** Site par work ke liye material issue karne par stock kam karne ke liye.

> **1.** Inventory \> Site Material Issues \> New material issue click karein.
>
> **2.** Construction site aur Material select karein. Book stock auto-show hota hai; isko type nahi karna.
>
> **3.** Issue quantity bharein. Work front = kis kaam ke liye; Received by = kisne material liya.
>
> **4.** Remaining preview check karke Save record karein.

**Example:** Book stock 9 KUNTAL; Issue quantity 2; Work front = Column Casting; Received by = Raj.

**After action:** Issue ke baad site stock 7 KUNTAL bachega (agar koi aur posting na ho).

**Check:** Issue qty available stock se zyada nahi ho sakti. Posting final hoti hai; pehle site, unit aur quantity check karein.

**Access: View: signed-in staff \| Post: Admin, StoreKeeper**

## SCREEN 13 \| Supplier Management

PURCHASE • Open: Purchase \> Supplier Management • New: Add supplier

**Purpose:** Jinse material kharidte hain unke contact/details save karne ke liye.

> **1.** Supplier Management \> Add supplier click karein.
>
> **2.** Supplier code, Supplier name, Contact person, Phone aur City bharein.
>
> **3.** Save record click karein; baad mein View se verify karein.

**Example:** SUP-001, Sharma Cement Traders, Contact Rajesh.

**After action:** Supplier Purchase Invoice ke dropdown mein milne lagega.

**Check:** Outstanding yahan manually fill nahi karte; received bills se calculate hota hai.

**Access: View: signed-in staff \| Add/Edit: Admin, Accountant**

## SCREEN 14 \| Purchase Invoices

PURCHASE • Open: Purchase \> Purchase Invoices • New: New draft invoice

**Purpose:** Supplier ka bill pehle Draft banana aur goods aane par Receive karna.

> **1.** Purchase Invoices mein New draft invoice click karein.
>
> **2.** Supplier, Construction site, Supplier invoice no. aur Invoice date bharein.
>
> **3.** Add line se Material, Qty aur Rate add karein; Draft total check karein.
>
> **4.** Save record dabayein. Material physically milne par Draft View \> Receive all materials karein.

**Example:** 25 BAG cement x Rs 340 = Rs 8,500. Draft save par stock nahi badhega.

**After action:** Receive all materials ke baad quantity Site Stock mein add hogi aur supplier payable banega.

**Check:** Save record sirf Draft banata hai. Jab tak Receive all materials nahi hota, site stock aur supplier payable nahi badhte.

**Access: View: signed-in staff \| Draft: Admin, Accountant \| Receive: Admin, StoreKeeper**

## SCREEN 15 \| Purchase Returns

PURCHASE • Open: Purchase \> Purchase Returns • New: Return material

**Purpose:** Supplier ko goods wapas bhejne aur stock/payable ghatane ke liye.

> **1.** Purchase Returns \> Return material click karein.
>
> **2.** Received Purchase Invoice choose karein.
>
> **3.** Invoice material, Return quantity aur Return reason bharein.
>
> **4.** Available stock aur estimated supplier credit preview karke Save record karein.

**Example:** Received 25 BAG; 3 BAG damaged return karne hain.

**After action:** Site stock 3 BAG kam hoga; supplier payable bhi adjust hoga.

**Check:** Returnable quantity, site stock aur supplier payable sufficient hona chahiye. Return se stock aur payable dono reduce hote hain.

**Access: View: signed-in staff \| Return: Admin**

## SCREEN 16 \| Purchase Payments

PURCHASE • Open: Purchase \> Purchase Payments • New: Record payment

**Purpose:** Received Purchase Invoice ke against supplier payment record karne ke liye.

> **1.** Purchase Payments \> Record payment click karein.
>
> **2.** Received Purchase Invoice select karke Outstanding verify karein.
>
> **3.** Amount, Payment date, Method aur unique Reference bharein; Save record karein.
>
> **4.** Payment agar Unallocated hai to View \> Fund from account se Cash/Bank account select karein.

**Example:** Bill outstanding Rs 8,500; paid Rs 3,000; balance Rs 5,500 (before other adjustments).

**After action:** Supplier outstanding ghatega. Cash/Bank funding status alag verify karein.

**Check:** Recorded payment payable ko reduce karta hai; Fund from account book balance update karta hai. Actual bank transfer aur bank matching alag hain.

**Access: View: signed-in staff \| Record/Fund: Admin, Accountant \| Reverse: Admin**

## SCREEN 17 \| Supplier Outstanding

PURCHASE • Open: Purchase \> Supplier Outstanding

**Purpose:** Kis supplier ko kitne paise dene hain, ye report dekhne ke liye.

> **1.** Supplier Outstanding kholein.
>
> **2.** Search se supplier find karein.
>
> **3.** Received value, Paid, TDS withheld aur Outstanding compare karein.
>
> **4.** Zarurat par supplier record ya invoice detail open karein.

**Example:** Received Rs 50,000, paid Rs 35,000, TDS Rs 0 =\> balance Rs 15,000.

**After action:** Ye read-only calculated report hai.

**Check:** Draft invoice is report mein payable nahi banata.

**Access: View: signed-in staff \| Write: none**

## SCREEN 18 \| Purchase History

PURCHASE • Open: Purchase \> Purchase History

**Purpose:** Purane received purchases, returned qty aur net value dekhne ke liye.

> **1.** Purchase History kholein.
>
> **2.** From/To date, Project, Site, Material ya Supplier filter lagayein.
>
> **3.** Invoice no., Net qty, Returned aur Net value check karein.
>
> **4.** Export filtered CSV se list download karein.

**Example:** Is month TP Nagar ke cement purchases dekhne hain.

**After action:** Selected filters ke received material records dikhte hain.

**Check:** Is screen par naya purchase invoice create nahi hota.

**Access: View: signed-in staff \| Write: none**

## SCREEN 19 \| Customer Management

SALES & BILLING • Open: Sales & Billing \> Customer Management • New: Add customer

**Purpose:** Jinko construction bill banega unka record rakhne ke liye.

> **1.** Customer Management \> Add customer click karein.
>
> **2.** Customer code, Customer / client, Contact person, Phone, City bharein.
>
> **3.** Save karein; View se details check karein.

**Example:** CUS-101, Rohan Developers, Kanpur.

**After action:** RA bill issue karte waqt customer select kar sakte hain.

**Check:** Customer balance manually edit nahi hota; issued bills/receipts se banta hai.

**Access: View: signed-in staff \| Add/Edit: Admin, Accountant**

## SCREEN 20 \| Sales Invoices / RA Bills

SALES & BILLING • Open: Sales & Billing \> Sales Invoices / RA Bills • New: New RA draft

**Purpose:** Site par kiye gaye kaam ka RA Bill / Sales Invoice banane ke liye.

> **1.** Sales Invoices / RA Bills mein New RA draft kholein.
>
> **2.** Project, Period aur work line ka Description, Unit, Qty, Rate fill karein.
>
> **3.** Save record se Draft banayein; measurement verify karein.
>
> **4.** Admin View \> Issue RA bill se correct Customer select karke bill issue kare.

**Example:** Plaster work 40 SQM x Rs 500 = Rs 20,000 RA draft.

**After action:** Draft se receivable nahi banta; final Issue ke baad customer se amount due banta hai.

**Check:** ProjectManager Draft bana sakta hai, lekin Issue RA bill action Admin ke liye hai. Issued bill ka amount immutable hai.

**Access: View: signed-in staff \| RA Draft: Admin, ProjectManager \| Issue: Admin**

## SCREEN 21 \| Credit Notes

SALES & BILLING • Open: Sales & Billing \> Credit Notes • New: New credit note

**Purpose:** Issued RA bill mein kam amount/credit adjustment dene ke liye.

> **1.** Credit Notes \> New credit note click karein.
>
> **2.** Issued RA bill select karein.
>
> **3.** Credit amount aur clear Reason bharein.
>
> **4.** Available credit limit check karke Save karein.

**Example:** RA Bill Rs 20,000; approved work deduction Rs 2,000.

**After action:** Customer receivable Rs 2,000 kam hoga; material stock nahi badlega.

**Check:** Construction credit note koi physical stock return nahi hai.

**Access: View: signed-in staff \| Credit note: Admin**

## SCREEN 22 \| Sales History

SALES & BILLING • Open: Sales & Billing \> Sales History

**Purpose:** Kaunse RA bills issue hue, kitna collect hua, kitna due hai dekhne ke liye.

> **1.** Sales History kholein.
>
> **2.** From/To date aur Project filter select karein.
>
> **3.** Issued amount, Credited, Collected, Still due compare karein.
>
> **4.** Record View se details check karein.

**Example:** Rohan Flat ke pichhle mahine ke RA Bills aur collections dekhein.

**After action:** Ye report hai; isse new bill create nahi hota.

**Check:** Draft aur final issued status ko confuse mat karein.

**Access: View: signed-in staff \| Write: none**

## SCREEN 23 \| Customer Receipts

SALES & BILLING • Open: Sales & Billing \> Customer Receipts • New: Record receipt

**Purpose:** Customer se mila payment RA bill ke against record karne ke liye.

> **1.** Customer Receipts \> Record receipt click karein.
>
> **2.** Issued RA Bill select karein, phir Amount aur Receipt date bharein.
>
> **3.** Cash/Bank account aur unique Reference choose karein.
>
> **4.** Save record ke baad Customer Ledger aur selected Cash/Bank account cross-check karein.

**Example:** Rs 20,000 RA bill mein customer ne Rs 8,000 bank se diye.

**After action:** Bill outstanding kam hoga; chosen Cash/Bank book balance update ho sakta hai.

**Check:** Receipt sirf issued RA bill par ho sakti hai. Galat receipt ke liye Admin reversal workflow use karein, duplicate entry na karein.

**Access: View: signed-in staff \| Record: Admin, Accountant \| Reverse: Admin**

## SCREEN 24 \| Cash Account

ACCOUNTS • Open: Accounts \> Cash Account • New: Add cash account

**Purpose:** Company ka cash-in-hand account aur uska running balance maintain karne ke liye.

> **1.** Cash Account \> Add cash account click karein.
>
> **2.** Account code, Name, Opening date aur Opening balance bharein.
>
> **3.** Save karein; recorded cash receipts/payments ke baad balance dekhein.

**Example:** SITE-CASH, Site Petty Cash, Opening balance Rs 10,000.

**After action:** Cash account list mein opening/current balance milega.

**Check:** Cash balance aur bank balance alag hain.

**Access: View: signed-in staff \| Manage: Admin, Accountant**

## SCREEN 25 \| Bank Account

ACCOUNTS • Open: Accounts \> Bank Account • New: Add bank account

**Purpose:** Bank book accounts maintain karne ke liye.

> **1.** Bank Account \> Add bank account click karein.
>
> **2.** Account code, Name, Bank name, account last 4 aur Opening balance bharein.
>
> **3.** Save karke Account list mein verify karein.

**Example:** HDFC-MAIN, HDFC Bank, Last 4 = 1234.

**After action:** Bank book current balance transactions se update hoga.

**Check:** Book balance bank statement balance ke equal hona zaroori nahi; reconciliation alag hai.

**Access: View: signed-in staff \| Manage: Admin, Accountant**

## SCREEN 26 \| Bank Reconciliation

ACCOUNTS • Open: Accounts \> Bank Reconciliation • New: Add statement line / Import CSV

**Purpose:** Bank statement ki entries ko software ki recorded bank entries se match karne ke liye.

> **1.** Bank Reconciliation open karke Bank account select karein.
>
> **2.** Add bank statement line ya Import CSV (preview ke baad) use karein.
>
> **3.** Unmatched statement line par Match se existing book transaction choose karein.
>
> **4.** Unmatched counts check karein; Admin closing balance ya Unmatch correction kar sakta hai.

**Example:** Bank statement Rs 8,000 credit; book mein Rs 8,000 customer receipt hai -\> Match.

**After action:** Matched entry ka audit record banega; nayi money movement create nahi hoti.

**Check:** Match se naya payment/receipt nahi banta. Exact date, direction, amount aur reference verify karein.

**Access: View: signed-in staff \| Import/Match: Admin, Accountant \| Close/Unmatch: Admin**

## SCREEN 27 \| GST / TDS Register

ACCOUNTS • Open: Accounts \> GST / TDS Register • New: Review tax posting

**Purpose:** Received Purchase ya Issued RA Bill ke GST/TDS ka separate verified tax snapshot banane ke liye.

> **1.** GST / TDS Register \> Review tax posting click karein.
>
> **2.** Source document aur Invoice select karein.
>
> **3.** HSN/SAC, GST rate, state, tax mode aur eligible TDS provision verify karein.
>
> **4.** Preview calculation dekhein; Admin hi Post approved tax kar sakta hai.

**Example:** Purchase Invoice par verified GST slab choose karke preview check karein.

**After action:** Tax snapshot register mein post hota hai; original invoice principal balance auto tax-adjust nahi hota.

**Check:** GST/TDS values guess na karein. Ye statutory return filing nahi hai.

**Access: View: signed-in staff \| Preview: Admin, Accountant \| Post: Admin**

## SCREEN 28 \| Internal Transfers

ACCOUNTS • Open: Accounts \> Internal Transfers • New: New transfer

**Purpose:** Company ke apne Cash aur Bank accounts ke beech paise transfer record karne ke liye.

> **1.** Internal Transfers \> New transfer click karein.
>
> **2.** From account aur To account select karein.
>
> **3.** Transfer date, Amount aur unique Reference bharein.
>
> **4.** Save karke dono accounts ka balance check karein.

**Example:** Main Cash se Bank Account mein Rs 5,000 deposit.

**After action:** From balance kam aur To balance badhega.

**Check:** Same From aur To account select mat karein; bank matching alag hai.

**Access: View: signed-in staff \| Transfer: Admin, Accountant**

## SCREEN 29 \| Customer Ledger

ACCOUNTS • Open: Accounts \> Customer Ledger

**Purpose:** Ek customer ka bill, credit note aur receipt history dekhne ke liye.

> **1.** Customer Ledger kholein.
>
> **2.** Party dropdown mein Customer select karein.
>
> **3.** Date, Document, Debit, Credit, Balance lines padhein.
>
> **4.** Kisi relevant bill/receipt ki detail cross-check karein.

**Example:** Rohan Developers ke Rs 20,000 bill, Rs 8,000 receipt, Rs 2,000 credit check karein.

**After action:** Running due amount report mein dikhai dega.

**Check:** Ledger read-only hai; correction original transaction se karein.

**Access: View: signed-in staff \| Write: none**

## SCREEN 30 \| Supplier Ledger

ACCOUNTS • Open: Accounts \> Supplier Ledger

**Purpose:** Ek supplier ka purchase, return, payment aur TDS history dekhne ke liye.

> **1.** Supplier Ledger kholein.
>
> **2.** Party select karein.
>
> **3.** Purchase invoice reference, debit/credit aur running balance dekhein.
>
> **4.** Outstanding report ke amount se compare karein.

**Example:** Sharma Cement Traders ke received bill aur paid voucher match karein.

**After action:** Supplier-wise payable history dikhegi.

**Check:** Payment entry aur Cash/Bank funding same cheez nahi hain.

**Access: View: signed-in staff \| Write: none**

## SCREEN 31 \| Day Book

ACCOUNTS • Open: Accounts \> Day Book

**Purpose:** Cash/Bank mein hui posted money-in aur money-out entries ek jagah dekhne ke liye.

> **1.** Day Book kholein.
>
> **2.** From/To date aur Money account filter choose karein.
>
> **3.** Voucher no., Type, Money in aur Money out padhein.
>
> **4.** Selected report ko Export filtered CSV se nikalein.

**Example:** Aaj company ke cash aur bank mein kitna movement hua?

**After action:** Funded movements ki list milegi.

**Check:** Ye full General Ledger ya actual bank statement nahi hai.

**Access: View: signed-in staff \| Write: none**

## SCREEN 32 \| Outstanding Report

ACCOUNTS • Open: Accounts \> Outstanding Report

**Purpose:** Customers se lena aur suppliers ko dena - dono balance ek report mein dekhne ke liye.

> **1.** Outstanding Report kholein.
>
> **2.** Party type: All / Customers / Suppliers select karein.
>
> **3.** Party search karke Outstanding, Payments, Adjustments dekhein.
>
> **4.** Details ko Customer/Supplier Ledger se confirm karein.

**Example:** Customer A se Rs 12,000 lena hai, Supplier B ko Rs 8,000 dena hai.

**After action:** Combined pending balances dikhte hain.

**Check:** Tax registers aur ledger balances ko ek hi number samajhkar na jodein.

**Access: View: signed-in staff \| Write: none**

# 08 \| Common problems: quick fix

| **Problem**                            | **Check / fix**                                                 |
|----------------------------------------|-----------------------------------------------------------------|
| Login fail                             | Email/password correct? API running? Account active?            |
| New button missing                     | Login role / permission verify karein                           |
| Site/Material not visible              | Active master + correct Project filter                          |
| No book stock                          | Stock Valuation par site + material; opening/receipt check      |
| Cannot issue quantity                  | Issue quantity available site stock se zyada nahi honi chahiye  |
| Purchase Draft mein stock same         | Receive all materials action pending hai                        |
| Duplicate material on invoice          | One material = one line per purchase draft                      |
| Outstanding confusing                  | Received invoice, return, payment, withholding check            |
| Payment recorded but account unchanged | Unallocated? Fund from account complete karein                  |
| Cannot bank match                      | Direction, date, amount and source transaction verify karein    |
| Tax different from invoice             | Tax snapshot original pre-tax principal balance se separate hai |

## Daily handover: 5 quick checks

> **1.** Project aur Site selection verify.
>
> **2.** Purchase: Draft/Received status alag dekhein.
>
> **3.** Site Issue: Available quantity se zyada issue na karein.
>
> **4.** Payment/Receipt: Date, Reference, Account aur Amount check.
>
> **5.** Closing time par Stock Valuation, Day Book aur Outstanding review.

## Source and image note

Based on SR Construction development branch screen definitions, frontend actions, API workflows and opened LAN tab reviewed on 23 Nov 2026. Live LAN build aur repository commit ka exact parity independent runtime testing se verify nahi hua. Sample data illustrative hai.

The original illustrated DOCX/PDF edition uses reconstructed UI references, not real browser screenshots. Those images are not included in this GitHub text edition. No real customer passwords or bank details included.

Repository: https://github.com/dharmendra1031/sr_construction/tree/development