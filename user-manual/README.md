# SR Construction — User Manual (Easy Hinglish)

**Version:** Client V6.0 · **Dated:** 2 December 2026 · **Source:** `development` branch

> Current client guide: 32 screen guides, daily workflows, permissions and troubleshooting.

---

**SR CONSTRUCTION**

**User Manual**

Easy Hinglish \| Exact Screen & Button Names

Current step-by-step text edition. Training examples use sample data.

| **WHAT YOU WILL LEARN** 32 screen guides explained • practical workflows • Which field to fill • What happens after Save • Role-wise permission • Quick troubleshooting |
|----------------------------------------------------------------------------------------------------------------------------------------------------------------|

**Version 6.0 | 2 December 2026**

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
| Save / Post / Confirm      | Button naam batata hai ki draft save hoga ya final posting |
| Cancel                     | Entry save kiye bina form close karna                  |
| Export filtered CSV        | Selected filters ki list download karna                |
| Draft                      | Saved hai, lekin final receipt/issue abhi nahi hui     |
| Received / Issued / Posted | Relevant business operation final ho chuka             |

## Save se pehle 6 checks

**Project/Site • Supplier/Customer • Material + Unit • Quantity • Amount/Date • Reference**

| **SECURITY** Browser refresh hone par dobara sign in karna pad sakta hai. Password share na karein. Financial posting ko sample/test ke bina practice na karein. |
|------------------------------------------------------------------------------------------------------------------------------------------------------------------|

## Manual kaise padhein

Is edition mein instructions text-only hain. Current development source ke hisaab se screen names use kiye gaye hain; live deployment version aur permissions alag ho sakti hain.

# 02 \| Kaam ka best order

Sabse pahle masters, uske baad transactions, phir reports. Ek simple working sequence:

## A. Project setup

Customer Management \> Add customer → Projects \> New project → Construction Sites \> Add site → Inventory \> Material Settings (Groups, Subgroups, Categories, Units) → Material / Item Master \> Add material

## B. site stock

Opening Stock (sirf old stock ke liye) ya Purchase Invoices \> Receive all materials → Site Material Issues \> New material issue → Location Stock mein balance verify

## C. Purchase & supplier

Supplier Management \> Add supplier → Purchase Invoices \> New draft invoice → Goods Receive all materials → Purchase Payments \> Record payment; zarurat par Select paying account

## D. Customer billing

Customer Management \> Add customer → Sales Invoices / RA Bills \> New RA draft → Admin Issue RA bill for project client → Customer Receipts \> Record receipt; Sales Invoices / RA Bills ka History tab check

## E. Finance & reports

Cash / Bank Account masters → Internal Transfers, Customer Ledger, Supplier Ledger → Outstanding Report aur Day Book

| **IMPORTANT DIFFERENCE** Purchase Draft stock nahi badhata. Receive all materials stock add karta hai. Supplier Payment record karna aur Cash/Bank se fund karna alag steps hain. |
|-----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|

# 03 \| Roles: kaun kya kar sakta hai?

| **Role**       | **Use cases / allowed actions**                                                                          |
|----------------|----------------------------------------------------------------------------------------------------------|
| Admin          | All approved masters + stock posting + purchase return + RA issue + credit notes + financial corrections |
| ProjectManager | Projects/Sites edit, Material master edit, RA measurement draft; final RA Issue Admin karta hai          |
| StoreKeeper    | Material master, Opening Stock, Stock Adjustment, Site Material Issue, Purchase Receive                  |
| Accountant     | Supplier/Customer, Purchase Draft, Supplier Payment/Funding, Customer Receipt, Cash/Bank    |
| Viewer         | Permitted records/reports view only; posting nahi                                                        |

Exact access server-side check hota hai. Button dikhne/na dikhne par bhi server final authority hai.

## Terms ki short dictionary

| **Term**          | **Meaning**                                                          |
|-------------------|----------------------------------------------------------------------|
| Available stock        | Software ke hisaab se available stock; manually type nahi karte      |
| Quantity to issue    | Site work ke liye kitna material nikala                              |
| Work / location        | Site par kahan/kis kaam ke liye material issue hua                   |
| Issued to       | Material kis staff/worker ko hand over hua                           |
| Physical quantity | Manual counting ke baad actual quantity                              |
| RA Bill           | Construction work measurement ke against issued bill                 |
| Outstanding       | Customer se lena / supplier ko dena baaki amount                     |
| Funding           | Recorded supplier payment ko company Cash/Bank account se link karna |

# 04 \| Practical example: Site Material Issue

**Situation: TP Nagar site par 9 KUNTAL material hai. Column Casting ke kaam ke liye 2 KUNTAL dene hain.**

## Follow these steps

> **1.** Inventory \> Material Issue \> New material issue
>
> **2.** Construction site: rohan flat / tp nagar; Material: SA0001
>
> **3.** Available stock = 9 KUNTAL (system display; user input nahi)
>
> **4.** Quantity to issue = 2
>
> **5.** Work / location = Column Casting; Issued to = Raj
>
> **6.** Remaining = 7 KUNTAL preview ke baad Confirm material issue

| **RESULT** Stock 9 - 2 = 7 KUNTAL, agar beech mein koi aur posting na ho. Galat site/material select hua to posting ko simply edit nahi kar sakte. |
|----------------------------------------------------------------------------------------------------------------------------------------------------|

# 05 \| Practical example: Purchase to Stock to Payment

| **Stage**   | **User action**                                       | **Business impact**                       |
|-------------|-------------------------------------------------------|-------------------------------------------|
| 1\. Draft   | Purchase Invoices \> New draft invoice \> Save purchase draft | Stock: no change; Payable: no change      |
| 2\. Receive | Draft View \> Receive all materials                   | site stock +Qty; Supplier payable created |
| 3\. Payment | Purchase Payments \> Record payment                   | Supplier outstanding reduces              |
| 4\. Funding | Payment View \> Select paying account                     | Cash/Bank book balance reduces            |
| 5\. Review  | Outstanding Report / Supplier Ledger   | Outstanding and account balances checked   |

Example: Cement 25 BAG × Rs 340 = Rs 8,500. Goods received; then Rs 3,000 supplier payment.

Outstanding after payment: Rs 5,500 (assuming no returns, deductions or other changes). Cash/Bank book sirf funding ke baad debit hota hai.

| **AVOID THIS MISTAKE** Save purchase draft par Draft banne ko physical delivery mat samjhein. Payment record ho gaya = bank transfer executed, aisa bhi nahi hai. |
|-----------------------------------------------------------------------------------------------------------------------------------------------------------|

# 06 \| Practical example: RA Billing & Collection

| **Step** | **What to do**                                       | **Result**                                   |
|----------|------------------------------------------------------|----------------------------------------------|
| 1        | Sales Invoices / RA Bills \> New RA draft            | Measurement draft, no receivable             |
| 2        | Project, Period, work Qty and Rate fill, Save record | Draft amount saved                           |
| 3        | Admin \> View \> Issue RA bill \> Verify project client    | Issued bill; customer receivable             |
| 4        | Customer Receipts \> Record receipt                  | Receivable reduces; selected account updated |
| 5        | Sales Invoices / RA Bills (History tab) / Customer Ledger                      | Credited, collected, balance verified        |

Example: Plastering 40 SQM × Rs 500 = Rs 20,000. Customer ne Rs 8,000 pay kiye, to Rs 12,000 due (without other credits).

| **PERMISSIONS** ProjectManager RA Draft bana sakta hai. Final Issue RA bill action Admin ko available hai. Issued amount ko silently edit nahi karna chahiye. |
|---------------------------------------------------------------------------------------------------------------------------------------------------------------|

# 07 \| Screen index

Neeche kisi screen naam par click karke guide par ja sakte hain.

**PROJECTS & DASHBOARD**

> [01 Dashboard](#screen-01-dashboard)

> [02 Projects](#screen-02-projects)

> [03 Construction Sites](#screen-03-construction-sites)

**INVENTORY**

> [31 Warehouse Master](#screen-31-warehouse-master)

> [32 Material Transfer](#screen-32-material-transfer)

> [04 Material / Item Master](#screen-04-material-item-master)

> [05 Opening Stock](#screen-05-opening-stock)

> [06 Stock Adjustment](#screen-06-stock-adjustment)

> [07 Location Stock](#screen-07-site-stock)

> [08 Site Material Issues](#screen-08-site-material-issues)

> [09 Material Groups](#screen-09-material-groups)

> [10 Material Subgroups](#screen-10-material-subgroups)

> [11 Material Categories](#screen-11-material-categories)

> [12 Material Units](#screen-12-material-units)

**PURCHASE**

> [13 Supplier Management](#screen-13-supplier-management)

> [14 Purchase Invoices](#screen-14-purchase-invoices)

> [15 Purchase History](#screen-15-purchase-history)

> [16 Purchase Returns](#screen-16-purchase-returns)

> [17 Purchase Payments](#screen-17-purchase-payments)

**SALES & BILLING**

> [18 Customer Management](#screen-18-customer-management)

> [19 Sales Invoices / RA Bills](#screen-19-sales-invoices-ra-bills)

> [20 Sales History](#screen-20-sales-history)

> [21 Credit Notes](#screen-21-credit-notes)

> [22 Customer Receipts](#screen-22-customer-receipts)

**ACCOUNTS**

> [23 Cash Account](#screen-23-cash-account)

> [24 Bank Account](#screen-24-bank-account)

> [25 Internal Transfers](#screen-25-internal-transfers)

> [26 Customer Ledger](#screen-26-customer-ledger)

> [27 Supplier Ledger](#screen-27-supplier-ledger)

> [28 Day Book](#screen-28-day-book)

> [29 Outstanding Report](#screen-29-outstanding-report)

> [30 Supplier Outstanding](#screen-30-supplier-outstanding)

## SCREEN 01 \| Dashboard

DASHBOARD • Open: Dashboard

**Purpose:** Software ka main menu. Yahin se Project, Stock, Purchase, Billing aur Accounts screens khulti hain.

> **1.** Sign in ke baad left menu mein apna section dekhein.
>
> **2.** Projects ya Inventory jaise screen naam par click karein.
>
> **3.** Jahan Project filter ho, wahan sahi project select karein.

**Example:** Material ki quantity dekhni hai? Inventory \> Location Stock kholiye.

**After action:** Is screen se koi stock ya payment entry save nahi hoti.

**Check:** Dashboard real API data se active projects, pending work aur (Admin/Accountant ke liye) account balances dikhata hai. Card par click karke related list open karein. Unavailable ka matlab data load nahi hua; Refresh se try karein.

**Access: Read: signed-in staff \| Write: none**

## SCREEN 02 | Projects

**Open:** Projects → Projects → New project.

**Purpose:** Har contract ko existing Client (Customer Master) se link karna.

1. Pehle Sales & Billing → Customer Management mein client search karein. Agar nahi hai to Add customer se banayein.
2. Projects → New project kholein. Project code, Project name aur baaki required details bharein.
3. Find client by code or name mein search karein; Client * dropdown se existing customer select karein. Free-text client naam par depend na karein.
4. Location, Project manager, Contract value aur Progress (%) check karke Save record karein.
5. View se project aur linked client verify karein. Construction Sites mein isi project ke under sites banayein.
6. Work complete hone par View mein Complete project action use karein, agar allowed ho. Completion aur financial closing alag hain; final settlement ke liye [Closing guide](#project-completion-and-financial-closing) padhein.

**Example:** Customer Rohan Developers → Project Rohan Flat → Site TP Nagar.

**Result:** Project client RA bill ke bill-to client ka source hai. Wrong customer select karke bill issue na karein.

**Access:** Admin / ProjectManager for project management; final financial closing/reopening restricted.

## SCREEN 03 \| Construction Sites

PROJECTS • Open: Projects \> Construction Sites • New: Add site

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
> **4.** Standard rate, Minimum stock bharkar Save karein.

**Example:** CEMENT-43, Cement OPC 43, Unit BAG, Minimum stock 20.

**After action:** Material Purchase, Opening Stock aur Site Issues mein select hoga.

**Check:** Material Master mein quantity nahi daali jaati; stock entry alag se hoti hai.

**Access: View: signed-in staff \| Add/Edit: Admin, ProjectManager, StoreKeeper**

## SCREEN 05 | Opening Stock

**Open:** Inventory → Opening Stock → New opening entry.

**Purpose:** Software shuru karte waqt already available materials record karein. New purchases ke liye Purchase Invoices use karein.

1. Warehouse mein stock daalna ho to All projects select karein; specific project filter warehouse ko hide karta hai.
2. New opening entry kholein. Stock location se correct Site ya Warehouse select karein.
3. Material, Quantity aur Unit cost bharein. Material master ka Unit verify karein.
4. Add material se isi location ke aur materials add karein (maximum 100 distinct materials); same material repeat na karein.
5. Line values aur Opening value check karke Post opening stock click karein.
6. Register mein OS voucher ka View kholein aur sab lines verify karein. Location Stock mein location/material filter se balance check karein.

**Example:** Main Godown: Cement 100 BAG × ₹350 = ₹35,000; Steel 200 KG × ₹60 = ₹12,000. Total value ₹47,000; quantities ko aapas mein add nahi karein.

**Result:** Sab lines ek voucher mein post hoti hain. Kisi line ka validation fail ho to poora voucher reject hota hai. Same location/material ki purani posted stock history ho to opening dobara post na karein.

**Access:** Admin, StoreKeeper.

## SCREEN 06 | Stock Adjustment

**Open:** Inventory → Stock Adjustment → New adjustment.

1. Correct Site ya Warehouse ko Stock location mein select karein (warehouse ke liye All projects).
2. Material select karein aur Available / book stock load hone dein.
3. Actual counted physical quantity enter karein; difference system calculate karta hai. Zero actual stock bhi genuine count ho sakta hai.
4. Add material se aur changed materials add karein (maximum 50 distinct materials); unchanged lines remove karein.
5. Adjustment reason mein actual reason likhein, jaise physical count difference. Post stock adjustment click karein.
6. ADJ voucher View aur Location Stock se verify karein. Book stock badal gaya ho to Refresh book stock use karein, count dobara verify karein, phir post karein.

**Example:** Book 20 BAG, physical 18 BAG → difference −2 BAG. User 18 enter karega, −2 nahi.

**Result:** All changes ek saath post hoti hain. Purchase, issue ya transfer ko adjustment bana kar bypass na karein.

**Access:** Admin, StoreKeeper.

## SCREEN 07 | Location Stock

**Open:** Inventory → Location Stock.

1. Project filter se project select karein; independent warehouse dekhne ke liye All projects use karein.
2. Location filter mein exact Site / Warehouse aur Material filter mein item select karein.
3. Available quantity, Stock level, Average cost aur Stock value padhein.
4. Total across filtered pages action available ho to poori filtered list ka total dekhein; current page subtotal ko complete total na samjhein.
5. Company-level summary mein Site stock, Warehouse stock aur In transit value alag padhein. Resolved transit loss inventory value mein include nahi hota.

**Example:** Site A 80 BAG; Warehouse 30 BAG; transfer transit 10 BAG. Site A ya warehouse mein transit stock available nahi hai. Agar sab ek hi material/unit hain, total physical-plus-transit quantity 120 BAG hai.

**Result:** Read-only report. Correction original receipt, issue, transfer ya authorized adjustment se karein.

## SCREEN 08 | Site Material Issues

**Open:** Inventory → Material Issue → New material issue.

1. Construction site select karein.
2. Work / location (kis kaam ke liye) aur Issued to (kisne liya) ek baar bharein.
3. Material select karein; Available stock system dikhata hai. Quantity to issue enter karein.
4. Add material se aur items jodein (up to 50 distinct materials). Remaining preview har line par check karein.
5. Confirm material issue click karein. Kisi line mein insufficient stock ho to poora voucher reject hoga.
6. Register mein ek issue voucher ka View kholein. All lines, quantities aur posted costs verify karein; Location Stock mein updated balance check karein.

**Example:** Cement 9 BAG mein se 2 BAG issue → 7 BAG remaining; Steel 20 KG mein se 5 KG → 15 KG remaining. Dono ki quantities add na karein.

**Important:** Issue site consumption hai; dusri site/warehouse bhejne ke liye Material Transfer use karein. Posted issue silently edit na karein.

**Access:** Admin, StoreKeeper.

## SCREEN 09 \| Material Groups

INVENTORY • Open: Inventory \> Material Settings \> Groups • New: Add group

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

## SCREEN 10 \| Material Subgroups

INVENTORY • Open: Inventory \> Material Settings \> Subgroups • New: Add subgroup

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

## SCREEN 11 \| Material Categories

INVENTORY • Open: Inventory \> Material Settings \> Categories • New: Add category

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

## SCREEN 12 \| Material Units

INVENTORY • Open: Inventory \> Material Settings \> Units • New: Add unit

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

## SCREEN 14 | Purchase Invoices

**Open:** Purchase → Purchase Invoices → New draft invoice.

1. Supplier select karein. Supplier master missing ho to pehle Supplier Management mein banayein.
2. Receive material at mein actual receiving Site ya Warehouse select karein. Warehouse missing ho to All projects aur Warehouse Master check karein.
3. Supplier invoice reference/number, invoice date aur required header fields bharein.
4. Material, Quantity aur Rate enter karein. Add material se aur distinct items add karein; same material repeat na karein.
5. Total check karke Save purchase draft click karein. Draft ko actual receipt na samjhein.
6. Physical goods aur invoice lines match hone par authorized user Draft → View → Receive all materials kare. Puri listed quantities received na hui hon to all-receive confirm na karein.
7. Received invoice View, Location Stock aur Supplier Ledger/Outstanding se confirm karein.
8. Supplier payment ke liye Purchase Payments guide follow karein.

**Example:** Cement 25 BAG × ₹340 = ₹8,500. Draft se stock/payable unchanged; Receive all materials ke baad destination stock +25 BAG aur ₹8,500 payable (other adjustments absent).

**Access:** Draft: Admin, Accountant; Receive: Admin, StoreKeeper.

## SCREEN 15 | Purchase History

**Open:** Purchase → Purchase Invoices → History.

1. From/To date, Project, Location, Material ya Supplier filters as applicable select karein.
2. Invoice wise mode default hai: ek invoice ek row. Material filter matching invoices choose karta hai, complete invoice amount dikhata hai.
3. Material wise mode select karein jab sirf particular material ki quantity/value chahiye.
4. Net value, return information aur original invoice View se reconcile karein. Different units ko add na karein.
5. Export filtered CSV se current filters ka report nikalein, agar option available ho.

**Result:** Read-only report; invoice aur material wise totals ka meaning alag hai.

## SCREEN 16 | Purchase Returns

**Open:** Purchase → Purchase Returns → Return material.

1. Received Purchase Invoice select karein.
2. Invoice ke returnable materials aur original receiving location ka available stock check karein.
3. Sirf actual returned items ki Return quantity enter karein. Other items zero rahne dein.
4. Return reason likhein, quantity/credit preview verify karein aur confirmation action use karein.
5. Return register mein ek voucher ka View kholein; all returned lines verify karein.
6. Original location stock, Supplier Ledger aur Outstanding Report se reconcile karein.

**Example:** 25 BAG cement received, 3 BAG return; original location stock −3 BAG. Supplier credit applicable invoice valuation ke hisaab se.

**Important:** Available stock, returnable quantity aur supplier outstanding validation poore voucher par lagu hoti hai; failure mein poora voucher reject. Already paid invoice ke case mein system rejection ko bypass na karein; Admin se correction review karayein.

**Access:** Admin.

## SCREEN 17 | Purchase Payments

**Open:** Purchase → Purchase Payments → Record payment.

1. Received invoice choose karein; Supplier aur Outstanding verify karein.
2. Amount, Payment date, Method aur unique Reference enter karein.
3. Same supplier ki aur invoices ek payment mein settle karni hon to additional invoice allocation add karein aur har invoice ka amount alag enter karein. Different suppliers ke liye separate vouchers banayein.
4. Total allocated payment check karke Save record karein.
5. Payment voucher View → Select paying account mein actual Cash/Bank account choose karein. Combined amount ke liye sufficient account balance verify karke Update paying account karein.
6. Payment register mein consolidated voucher, Supplier Ledger mein invoice-wise allocation, Day Book/Cash/Bank mein funded movement verify karein.
7. Galat payment ho to Admin complete voucher reversal action use kare; individual child allocations reverse nahi hoti. Funded reversal mein restored funds confirmation check karein.

**Example:** Invoice A ₹8,500 due, B ₹2,000 due. A ko ₹3,000 aur B ko ₹2,000 = one ₹5,000 payment. Remaining total ₹5,500. Cash/Bank balance funding ke baad ₹5,000 ghatta hai.

**Important:** Account pending ka matlab payment record hai, account funding baaki hai. Actual cash/bank transfer software record se separately verify karein.

**Access:** Admin, Accountant record/fund; Admin reverse.

## SCREEN 18 \| Customer Management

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

## SCREEN 19 | Sales Invoices / RA Bills

**Open:** Sales & Billing → Sales Invoices / RA Bills → New RA draft.

1. Project select karein; project ka linked Client sahi hona chahiye.
2. Period aur work line Description, Unit, Qty, Rate bharein; Add work line se aur measurement lines add karein.
3. Calculated amount verify karke Save RA draft karein. Draft se customer outstanding nahi banta.
4. Admin Draft View → Issue RA bill kholein.
5. Bill-to client (from project) verify karein. Wrong/unavailable client ho to issue rok kar project linkage review karein.
6. Required issue details verify karke final Issue RA bill action confirm karein.
7. Issued status, Sales History aur Customer Ledger mein amount verify karein. Customer Receipts se collection record karein.

**Example:** Plaster 40 SQM × ₹500 = ₹20,000. Issue ke baad ₹20,000 receivable; ₹8,000 receipt ke baad ₹12,000 due (other credits absent).

**Important:** Issued RA bill construction sales invoice hai. Issued amount ko direct edit na karein; authorized Credit Notes/correction workflow use karein.

**Access:** Admin/ProjectManager draft; Admin issue.

## SCREEN 20 \| Sales History

SALES & BILLING • Open: Sales & Billing \> Sales Invoices / RA Bills \> History

**Purpose:** Kaunse RA bills issue hue, kitna collect hua, kitna due hai dekhne ke liye.

> **1.** Sales Invoices / RA Bills kholein aur History tab select karein.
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

## SCREEN 22 | Customer Receipts

**Open:** Sales & Billing → Customer Receipts → Record receipt.

1. Issued RA bill with outstanding select karein; correct customer check karein.
2. Received into se actual Cash/Bank account, receipt date, reference aur amount enter karein.
3. Same customer ne multiple bills ka payment ek saath kiya ho to additional RA bill add karein aur allocation amount alag bharein. Zarurat par Load more bills use karein.
4. Total receipt verify karke Record receipt karein.
5. Receipt register mein ek voucher, Customer Ledger mein bill-wise allocation aur Day Book/selected account mein consolidated movement check karein.
6. Galat entry mein Admin complete voucher reversal action use kare; individual allocations separately reverse nahi hoti.

**Example:** Bill A ₹12,000 due, B ₹5,000 due. A ₹8,000 + B ₹5,000 = one ₹13,000 receipt. Remaining ₹4,000.

**Access:** Admin, Accountant record; Admin reverse.

## SCREEN 23 \| Cash Account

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

## SCREEN 24 \| Bank Account

ACCOUNTS • Open: Accounts \> Bank Account • New: Add bank account

**Purpose:** Bank book accounts maintain karne ke liye.

> **1.** Bank Account \> Add bank account click karein.
>
> **2.** Account code, Name, Bank name, account last 4 aur Opening balance bharein.
>
> **3.** Save karke Account list mein verify karein.

**Example:** HDFC-MAIN, HDFC Bank, Last 4 = 1234.

**After action:** Bank book current balance transactions se update hoga.

**Check:** Book balance ko actual bank statement se separately verify karein.

**Access: View: signed-in staff \| Manage: Admin, Accountant**

## SCREEN 25 \| Internal Transfers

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

**Check:** Same From aur To account select mat karein.

**Access: View: signed-in staff \| Transfer: Admin, Accountant**

## SCREEN 26 \| Customer Ledger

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

## SCREEN 27 \| Supplier Ledger

ACCOUNTS • Open: Accounts \> Supplier Ledger

**Purpose:** Ek supplier ka purchase, return, payment aur recorded deductions ki history dekhne ke liye.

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

## SCREEN 28 \| Day Book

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

## SCREEN 29 \| Outstanding Report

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

**Check:** Party balance ko ledger ke transaction records se verify karein.

**Access: View: signed-in staff \| Write: none**

## SCREEN 30 \| Supplier Outstanding

ACCOUNTS • Open: Accounts \> Outstanding Report \> Supplier summary

**Purpose:** Kis supplier ko kitne paise dene hain, ye report dekhne ke liye.

> **1.** Outstanding Report kholein aur Supplier summary tab select karein.
>
> **2.** Search se supplier find karein.
>
> **3.** Received value, Paid, Deductions aur Outstanding compare karein.
>
> **4.** Zarurat par supplier record ya invoice detail open karein.

**Example:** Received Rs 50,000, paid Rs 35,000, Deductions Rs 0 =\> balance Rs 15,000.

**After action:** Ye read-only calculated report hai.

**Check:** Draft invoice is report mein payable nahi banata.

**Access: View: signed-in staff \| Write: none**

## SCREEN 31 | Warehouse Master

**Open:** Inventory → Warehouse Master → Add warehouse.

1. Warehouse code, Warehouse name, Location aur Store in-charge bharein.
2. Save action se master save karein. Warehouse list → View se details/status verify karein.
3. Opening Stock, Purchase Invoices ya Material Transfer mein independent Warehouse / name select karein.
4. Location Stock mein All projects aur warehouse filter se balance dekhein.

**Example:** WH-01 / Main Godown. Warehouse kisi ek project's construction site nahi hai. Warehouse master save karne se stock automatic add nahi hota.

## SCREEN 32 | Material Transfer

**Open:** Inventory → Material Transfer → Dispatch material.

1. From location mein jahan se material niklega woh Site/Warehouse select karein.
2. To location mein destination choose karein. Source aur destination same nahi ho sakte. Site→Site, Site→Warehouse, Warehouse→Site, Warehouse→Warehouse supported hain.
3. Material select karein, available stock check karein, Quantity bharein. Add material se aur distinct items jodein; optional Remarks likhein.
4. Dispatch material confirm karein. Source stock kam hoga, destination abhi nahi badhega. Material in transit hoga.
5. Register mein MV voucher search karein → View → Receive pending materials.
6. Receive now column mein physically received quantity har line ke liye bharein; pending line abhi receive na hui ho to zero rakhein. Post receipt click karein.
7. Partial receipt ke baad bachi quantity in transit rahegi. Baad mein isi voucher se remaining receipt post karein.
8. Actual shortage/damage final confirm ho to Admin View mein relevant line ka Resolve loss → Discrepancy type (Shortage/Damage), Quantity aur Reason bharkar Resolve transfer loss kare.
9. Register View se Sent, Received, Loss, In transit aur values verify karein. Pending/closed filters poore voucher par apply hote hain. Old single-material MT vouchers bhi View se access hote hain.

**Example:** Warehouse mein 100 BAG cement; 30 BAG Site A dispatch kiye → warehouse 70, site +0, transit 30. Site 25 receive kare → site +25, transit 5. Baad mein 4 receive aur 1 confirmed shortage resolve ho → site +29 total, transit zero, loss 1 BAG.

**Important:** Dispatch ke baad dobara purchase/opening entry se destination stock na badhayein. Transit loss aur actual receipt alag actions hain. Different units add nahi hote. 

## Project completion and financial closing

1. Project ki linked Client, sites aur pending stock/financial entries check karein.
2. Construction Sites mein site View se available status action use karein only after actual work/stock/transit checks; material physically move karna ho to Material Transfer use karein, artificial zero adjustment nahi.
3. Projects → View → Complete project when operations actually complete and system permits.
4. Admin project View mein financial closing review action kholein. Operational completion, Active sites, Sites with stock / transit, Pending purchase invoices, Pending RA bills, Client outstanding, Supplier outstanding aur Pending payment funding check karein.
5. Closing blocked ho to listed blockers ke original workflows complete karein. Outstanding ko fake payment se clear na karein.
6. Ready to close hone par Reason bharein → Financially close project.
7. Financial audit history mein action, date/time, user ID aur reason verify karein.
8. Authorized Admin ko genuine correction chahiye to Reopen financial settlement with reason; operational reopening (Reopen project) separate action hai. Correction ke baad settlement review dobara karein.

**Important:** Operational completion financial closing nahi hai. Closed project ke financial transactions locked ho sakte hain; system validation ko bypass na karein.

# 08 | Common problems: quick fix

| **Problem**                            | **Check / fix**                                                 |
|----------------------------------------|-----------------------------------------------------------------|
| Login fail                             | Email/password correct? API running? Account active?            |
| New button missing                     | Login role / permission verify karein                           |
| Location/Material not visible              | Active master + correct Project filter; warehouse ke liye All projects                          |
| No book stock                          | Location Stock par site + material; opening/receipt check      |
| Cannot issue quantity                  | Quantity to issue available site stock se zyada nahi honi chahiye  |
| Purchase Draft mein stock same         | Receive all materials action pending hai                        |
| Duplicate material on invoice          | One material = one line per purchase draft                      |
| Outstanding confusing                  | Received invoice, return, payment, deductions check            |
| Payment recorded but account unchanged | Account pending? Select paying account complete karein                  |

## Search aur filters

Purchase Invoices aur RA Bills mein Status filter se draft/received/issued records alag dekhein. Purchase Payments mein supplier, invoice ya payment reference search karein aur Account pending / Account updated status chun sakte hain. Customer Receipts mein customer, bill ya receipt reference search karein. Clear filters se search aur filters reset karein.

## Daily handover: 5 quick checks

> **1.** Project aur Site selection verify.
>
> **2.** Purchase: Draft/Received status alag dekhein.
>
> **3.** Material Issue / Transfer: available quantity verify; pending transit review karein.
>
> **4.** Payment/Receipt: Date, Reference, Account aur Amount check.
>
> **5.** Closing time par Location Stock, Day Book aur Outstanding review.

## Source note

Updated using development tree c500be9e6231cb11483f450c578239f21077bf96, assets/data.js, assets/app.js and existing frontend workflow tests. Live deployment parity, fresh screenshots and end-to-end execution are not independently verified in this documentation change.

Sample data sirf training ke liye hai. No real customer passwords or bank details included.

Repository: https://github.com/dharmendra1031/sr_construction/tree/development
## Fast invoice entry

Purchase Invoice aur RA Bill mein desktop par ek material/work line ek compact row mein hai. Mobile par wahi fields aasani se fill karne ke liye wrap hoti hain. Amount auto-calculate hota hai; Add material/Add work line se aur entries jodein. Ek purchase invoice mein same material dobara select nahi kar sakte. Save purchase draft / Save RA draft se sirf draft save hota hai. Receive all materials / Issue RA bill se final posting hoti hai.

### Keyboard navigation

Enter moves to the next editable field after validation. Arrow Up returns to the previous editable field without validating the current value, and does not increase a numeric quantity or change a closed single-select value. Use Alt+Down to open a native dropdown, then choose an option. Multiline notes, date/time fields and native selection controls such as radio buttons retain their usual arrow-key behaviour. Tab and Shift+Tab remain available as standard browser navigation.

