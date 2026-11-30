# SR Construction — User Manual (Easy Hinglish)

**Version:** Client V5.2 · **Dated:** 24 November 2026 · **Source:** `development` branch

> Current client guide: 30 active views, daily workflows, permissions and troubleshooting.

---

**SR CONSTRUCTION**

**User Manual**

Easy Hinglish \| Exact Screen & Button Names

Current text edition for the simplified client release.

| **WHAT YOU WILL LEARN** 30 active views explained • 5 real workflows • Which field to fill • What happens after Save • Role-wise permission • Quick troubleshooting |
|----------------------------------------------------------------------------------------------------------------------------------------------------------------|

**Version 5.2 \| 24 November 2026**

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

Is edition mein instructions text-only hain. Actual screen labels aur permissions running UI mein verify karein.

# 02 \| Kaam ka best order

Sabse pahle masters, uske baad transactions, phir reports. Ek simple working sequence:

## A. Project setup

Projects \> New project → Construction Sites \> Add site → Inventory \> Material Settings (Groups, Subgroups, Categories, Units) → Material / Item Master \> Add material

## B. Site stock

Opening Stock (sirf old stock ke liye) ya Purchase Invoices \> Receive all materials → Site Material Issues \> New material issue → Site Stock mein balance verify

## C. Purchase & supplier

Supplier Management \> Add supplier → Purchase Invoices \> New draft invoice → Goods Receive all materials → Purchase Payments \> Record payment; zarurat par Select paying account

## D. Customer billing

Customer Management \> Add customer → Sales Invoices / RA Bills \> New RA draft → Admin Issue RA bill → Customer Receipts \> Record receipt; Sales Invoices / RA Bills ka History tab check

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
| 2\. Receive | Draft View \> Receive all materials                   | Site stock +Qty; Supplier payable created |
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
| 3        | Admin \> View \> Issue RA bill \> Customer select    | Issued bill; customer receivable             |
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

> [04 Material / Item Master](#screen-04-material-item-master)

> [05 Opening Stock](#screen-05-opening-stock)

> [06 Stock Adjustment](#screen-06-stock-adjustment)

> [07 Site Stock](#screen-07-site-stock)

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

**Example:** Material ki quantity dekhni hai? Inventory \> Site Stock kholiye.

**After action:** Is screen se koi stock ya payment entry save nahi hoti.

**Check:** Dashboard real API data se active projects, pending work aur (Admin/Accountant ke liye) account balances dikhata hai. Card par click karke related list open karein. Unavailable ka matlab data load nahi hua; Refresh se try karein.

**Access: Read: signed-in staff \| Write: none**

## SCREEN 02 \| Projects

PROJECTS • Open: Projects \> Projects • New: New project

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

## SCREEN 05 \| Opening Stock

INVENTORY • Open: Inventory \> Opening Stock • New: New opening entry

**Purpose:** Site par pehle se pada hua material system mein pehli baar daalne ke liye.

> **1.** Opening Stock \> New opening entry kholein.
>
> **2.** Construction site aur Material select karein.
>
> **3.** Opening quantity aur Unit cost (Rs) bharein; total value preview check karein.
>
> **4.** Post opening stock click karein.

**Example:** Rohan Flat / TP Nagar mein 100 BAG cement, Rs 350 per bag.

**After action:** Opening stock aur initial stock value add ho jayegi.

**Check:** Same Site + Material ka Opening Stock sirf ek baar post ho sakta hai. Existing quantities ko dobara opening na karein.

**Access: View: signed-in staff \| Post: Admin, StoreKeeper**

## SCREEN 06 \| Stock Adjustment

INVENTORY • Open: Inventory \> Stock Adjustment • New: New adjustment

**Purpose:** System stock aur physical counting mein difference sahi karne ke liye.

> **1.** Stock Adjustment \> New adjustment click karein.
>
> **2.** Site aur Material select karke Available stock dekhein.
>
> **3.** Site par gini hui Verified physical quantity bharein.
>
> **4.** Adjustment reason likhein, variance check karke Save karein.

**Example:** Available stock 20 BAG, actual count 18 BAG; reason = damaged bags.

**After action:** System 2 BAG ka minus adjustment post karega.

**Check:** Andaze se physical quantity mat bharein; count verify karein.

**Access: View: signed-in staff \| Post: Admin, StoreKeeper**

## SCREEN 07 \| Site Stock

INVENTORY • Open: Inventory \> Site Stock

**Purpose:** Kis site par kitna material bacha hai aur estimated value kya hai, ye dekhne ke liye.

> **1.** Site Stock kholein.
>
> **2.** Project, Site aur Material filters lagayein.
>
> **3.** Available quantity, Stock level, Average cost aur Stock value dekhein.
>
> **4.** Puri filtered list ka total chahiye to Total across filtered pages click karein.

**Example:** Site TP Nagar, Cement, on-hand 80 BAG dikh raha hai.

**After action:** Ye read-only report hai; is page par stock edit nahi hota.

**Check:** Visible stock value sirf current page ka subtotal ho sakta hai.

**Access: View: signed-in staff \| Write: none**

## SCREEN 08 \| Site Material Issues

INVENTORY • Open: Inventory \> Material Issue • New: New material issue

**Purpose:** Site par work ke liye material issue karne par stock kam karne ke liye.

> **1.** Inventory \> Material Issue \> New material issue click karein.
>
> **2.** Construction site aur Material select karein. Available stock auto-show hota hai; isko type nahi karna.
>
> **3.** Quantity to issue bharein. Work / location = kis kaam ke liye; Issued to = kisne material liya.
>
> **4.** Remaining preview check karke Confirm material issue karein.

**Example:** Available stock 9 KUNTAL; Quantity to issue 2; Work / location = Column Casting; Issued to = Raj.

**After action:** Issue ke baad site stock 7 KUNTAL bachega (agar koi aur posting na ho).

**Check:** Issue qty available stock se zyada nahi ho sakti. Posting final hoti hai; pehle site, unit aur quantity check karein.

**Access: View: signed-in staff \| Post: Admin, StoreKeeper**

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

## SCREEN 14 \| Purchase Invoices

PURCHASE • Open: Purchase \> Purchase Invoices • New: New draft invoice

**Purpose:** Supplier ka bill pehle Draft banana aur goods aane par Receive karna.

> **1.** Purchase Invoices mein New draft invoice click karein.
>
> **2.** Supplier, Construction site, Supplier invoice no. aur Invoice date bharein.
>
> **3.** Add line se Material, Qty aur Rate add karein; Draft total check karein.
>
> **4.** Save purchase draft dabayein. Material physically milne par Draft View \> Receive all materials karein.

**Example:** 25 BAG cement x Rs 340 = Rs 8,500. Draft save par stock nahi badhega.

**After action:** Receive all materials ke baad quantity Site Stock mein add hogi aur supplier payable banega.

**Check:** Save purchase draft sirf Draft banata hai. Jab tak Receive all materials nahi hota, site stock aur supplier payable nahi badhte.

**Access: View: signed-in staff \| Draft: Admin, Accountant \| Receive: Admin, StoreKeeper**

## SCREEN 15 \| Purchase History

PURCHASE • Open: Purchase \> Purchase Invoices \> History

**Purpose:** Purane received purchases, returned qty aur net value dekhne ke liye.

> **1.** Purchase Invoices kholein aur History tab select karein.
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

## SCREEN 16 \| Purchase Returns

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

## SCREEN 17 \| Purchase Payments

PURCHASE • Open: Purchase \> Purchase Payments • New: Record payment

**Purpose:** Received Purchase Invoice ke against supplier payment record karne ke liye.

> **1.** Purchase Payments \> Record payment click karein.
>
> **2.** Received Purchase Invoice select karke Outstanding verify karein.
>
> **3.** Amount, Payment date, Method aur unique Reference bharein; Save record karein.
>
> **4.** Payment save hone ke baad Select paying account shortcut se account select karein, ya baad mein Account pending record ke View se select karein.

**Example:** Bill outstanding Rs 8,500; paid Rs 3,000; balance Rs 5,500 (before other adjustments).

**After action:** Supplier outstanding ghatega. Cash/Bank balance tabhi badlega jab paying account select karke Update paying account karein.

**Check:** Recorded payment payable ko reduce karta hai; Select paying account book balance update karta hai. Actual bank transfer alag se karna hota hai.

**Access: View: signed-in staff \| Record/Fund: Admin, Accountant \| Reverse: Admin**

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

## SCREEN 19 \| Sales Invoices / RA Bills

SALES & BILLING • Open: Sales & Billing \> Sales Invoices / RA Bills • New: New RA draft

**Purpose:** Site par kiye gaye kaam ka RA Bill / Sales Invoice banane ke liye.

> **1.** Sales Invoices / RA Bills mein New RA draft kholein.
>
> **2.** Project, Period aur work line ka Description, Unit, Qty, Rate fill karein.
>
> **3.** Save RA draft se Draft banayein; measurement verify karein.
>
> **4.** Admin View \> Issue RA bill se correct Customer select karke bill issue kare.

**Example:** Plaster work 40 SQM x Rs 500 = Rs 20,000 RA draft.

**After action:** Draft se receivable nahi banta; final Issue ke baad customer se amount due banta hai.

**Check:** ProjectManager Draft bana sakta hai, lekin Issue RA bill action Admin ke liye hai. Issued bill ka amount immutable hai.

**Access: View: signed-in staff \| RA Draft: Admin, ProjectManager \| Issue: Admin**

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

## SCREEN 22 \| Customer Receipts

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

# 08 \| Common problems: quick fix

| **Problem**                            | **Check / fix**                                                 |
|----------------------------------------|-----------------------------------------------------------------|
| Login fail                             | Email/password correct? API running? Account active?            |
| New button missing                     | Login role / permission verify karein                           |
| Site/Material not visible              | Active master + correct Project filter                          |
| No book stock                          | Site Stock par site + material; opening/receipt check      |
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
> **3.** Site Issue: Available quantity se zyada issue na karein.
>
> **4.** Payment/Receipt: Date, Reference, Account aur Amount check.
>
> **5.** Closing time par Site Stock, Day Book aur Outstanding review.

## Source note

Based on the current development branch navigation, screen definitions and existing workflows. Live deployment parity is not independently verified.

Sample data sirf training ke liye hai. No real customer passwords or bank details included.

Repository: https://github.com/dharmendra1031/sr_construction/tree/development
## Fast invoice entry

Purchase Invoice aur RA Bill mein desktop par ek material/work line ek compact row mein hai. Mobile par wahi fields aasani se fill karne ke liye wrap hoti hain. Amount auto-calculate hota hai; Add material/Add work line se aur entries jodein. Ek purchase invoice mein same material dobara select nahi kar sakte. Save purchase draft / Save RA draft se sirf draft save hota hai. Receive all materials / Issue RA bill se final posting hoti hai.

## Material Issue — multiple materials in one voucher

Inventory → Material Issue → New material issue. Select the site, Work / location and Issued to once. Select each material, check available stock and enter its issue quantity. Use Add material to include more items (up to 50 distinct materials), or remove an unwanted line. Confirm material issue posts every line together; insufficient stock in any line rejects the whole voucher. The register shows one issue voucher; View opens all issued material lines and posted costs. Old single-material issues remain visible. Quantities with different units are never added together.

### Keyboard navigation

Enter moves to the next editable field after validation. Arrow Up returns to the previous editable field without validating the current value, and does not increase a numeric quantity or change a closed single-select value. Use Alt+Down to open a native dropdown, then choose an option. Multiline notes, date/time fields and native selection controls such as radio buttons retain their usual arrow-key behaviour. Tab and Shift+Tab remain available as standard browser navigation.

### Material Transfer Register

Each voucher occupies one row, including all of its materials. Pending and closed filters apply to the entire voucher, not individual lines. View shows material quantities, loss, transit value, and receipt/discrepancy history. Receive pending materials appears only while some material remains in transit. Older single transfers keep their MT number. Never add unlike material quantities together.

### Multi-material Purchase Return

Select a received purchase invoice. The return voucher displays every returnable material and its current stock at the original site or warehouse. Enter positive quantities only for materials being returned, enter a reason and confirm. Zero quantities are ignored. The entire voucher is validated together, including supplier outstanding. The return register shows one voucher and View shows all returned lines. Existing individual return records remain visible.

### Opening stock vouchers and purchase history

Post up to 100 distinct materials for a single site or warehouse in one Opening Stock voucher. All materials must be valid and have no earlier posted stock history at that location; any invalid line rejects the entire voucher. View opens all materials with their quantities, costs and amounts. Purchase History defaults to Invoice wise; Material wise is still available. In invoice mode, a material filter selects matching invoices and shows the complete invoice amounts. In material mode, only matching material quantities and values appear.

### Stock adjustment vouchers

Select one site or warehouse. Add up to 50 distinct materials, verify book stock, enter actual counted quantity and one reason. Remove unchanged material lines. The server rechecks the displayed book quantity under the stock lock and posts all changes together. If stock changed, refresh book stock and verify the count before retrying. View shows every material's book quantity, physical quantity and signed difference; unlike units are not added together.

### Customer receipt voucher

Select an issued RA bill with outstanding balance. Enter the amount, account, reference and date. Add another RA bill when the same customer pays multiple bills together; select each bill and its allocated amount. Load more bills if needed. The entire receipt posts in one transaction. The receipt register, Day Book and bank book show one voucher; the customer ledger retains each bill allocation. Reverse the full voucher from its View screen; individual child allocations cannot be reversed separately.

### Supplier payment voucher

Select a received purchase invoice and enter the allocated amount, reference, date and method. Add other invoices for the same supplier, entering each amount separately. All supplier payable allocations are recorded together. Select the paying Cash/Bank account from the payment voucher; the entire funding is posted once and requires enough money for the combined amount. Reverse the complete voucher from its View screen. Funded reversals require explicit confirmation of restored funds. Supplier ledger retains invoice-wise allocations; payment register, Day Book and bank book show the consolidated voucher. Existing single-invoice records remain valid.
