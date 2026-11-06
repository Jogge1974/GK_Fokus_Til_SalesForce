using System;
using System.Collections.Generic;

namespace MigrateFokusToSF.Domain.Models
{

    // =========================
    // Salesforce Contact – payload (create/update)
    // =========================
    public class ContactRow
    {
        public string FkRowId { get; set; }              // fk_rowid (Oracle/Siebel)
        public string SfAccountId { get; set; }          // Salesforce AccountId
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public string CellPhone { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string AccountId { get; set; }
        public object OwnerId { get; set; }
        public object CurrencyIsoCode { get; set; }
        public string RowId { get; set; }
    }


    // =========================
    // Salesforce Contact – local DB state (tbl_sf_contact)
    // =========================
    public class SfContactRow
    {

        // --- Nøkler / koblinger ---
        public string FkRowId { get; set; }              // fk_rowid (contact_id / billing_id)
        public string RowId { get; set; }                // row_id (integration id el.l.)
        public string SfContactId { get; set; }          // Salesforce Contact Id
        public string SfAccountId { get; set; }          // Salesforce Account Id

        // --- Persondata ---
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public string CellPhone { get; set; }
        public string Title { get; set; }

        // --- Metadata ---
        public string Description { get; set; }
        public string OwnerId { get; set; }
        public string CostCenterNo { get; set; }
        public int? Billing { get; set; }
        public int? Contact { get; set; }

        // --- Status ---
        public string ErrorMsg { get; set; }              // NULL = OK, tekst = feil

        // --- Hjelpere ---
        public bool HasError
        {
            get
            {
                return !string.IsNullOrWhiteSpace(ErrorMsg);
            }
        }

        public bool IsPersisted
        {
            get
            {
                return !string.IsNullOrWhiteSpace(SfContactId);
            }
        }

        public string AccountId { get; set; }
        public object CurrencyIsoCode { get; set; }
    }


    // =========================
    // Salesforce Account – local DB (tbl_sf_accounts)
    // =========================
    public class SfAccount
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string CustomerID__c { get; set; }
        public string CompanyRegistrationNumber__c { get; set; }
        public string ErrorMsg { get; set; }
        public DateTime? CreatedDt { get; set; }
        public DateTime? UpdatedDt { get; set; }
        public string DpRowId { get; set; }
        public string FkRowId { get; set; }
        public string ExternalID__c { get; set; }
        public string CostCenterNo { get; set; }
        public string DpId { get; set; }
    }


    // =========================
    // Oracle / Siebel avtale-data
    // =========================
    public class AvtaleRow
    {
        public DateTime? CREATED { get; set; }
        public string AVTALEID { get; set; }
        public string KAM1 { get; set; }
        public string KAM2 { get; set; }
        public string KAM3 { get; set; }
        public string KAM4 { get; set; }
        public string KAM5 { get; set; }

        public string Selskapid { get; set; }
        public string AvtaleNavn { get; set; }

        public string FP { get; set; }
        public string FP_ROW_ID { get; set; }
        public string INTEGRATION_ID { get; set; }
        public string ORGNO { get; set; }
        public string RESKONTRO { get; set; }

        public string SERVICE_FLG { get; set; }
        public string VALID_FLG { get; set; }

        public DateTime? EFF_DATE { get; set; }
        public DateTime? EFF_START_DT { get; set; }
        public DateTime? EFF_END_DT { get; set; }

        public string PO_NUM { get; set; }
        public string AMENDMENT { get; set; }
        public string AGREE_NUM { get; set; }

        public string contact_id { get; set; }
        public string contact_first_name { get; set; }
        public string contact_last_name { get; set; }
        public string contact_email_addr { get; set; }
        public string contact_work_ph_num { get; set; }
        public string contact_cell_phone { get; set; }
        public string contact_job_title { get; set; }
        public string contact_cust_stat_cd { get; set; }

        public string billing_id { get; set; }
        public string billingfirstname { get; set; }
        public string billinglastname { get; set; }
        public string billing_email_addr { get; set; }
        public string billing_work_ph_num { get; set; }
        public string billing_cell_phone { get; set; }
        public string billing_job_title { get; set; }
        public string billing_cust_stat_cd { get; set; }

        public string GK_SELSKAP { get; set; }
        public string DEPNO { get; set; }
        public string DEPNAME { get; set; }
        public string BYGGID { get; set; }
        public string BYGG_ADRESSE { get; set; }
        public string BYGG_POSTSTED { get; set; }
        public string BYGG_POSTNR { get; set; }
        public string Notat { get; set; }
        public string AvtaleType { get; set; }
        public string PrixIndex { get; set; }
        public string PrixProc { get; set; }

        public string AntFakturaer { get; set; }
        public string levbet { get; set; }

        public string KONTRAKT_DT { get; set; }
        public string PDANOTAT { get; set; }
        public string FPReferanse { get; set; }

        public string PrePaid { get; set; }
        public string PriceType { get; set; }
        
        public string AGREE_CD { get; set; }
    }


    // =========================
    // Samler alt som trengs for én avtale
    // =========================
    public class ContactPair
    {
        // Eksisterende (lokal DB)
        public SfContactRow ExistingContact { get; set; }
        public SfContactRow ExistingBilling { get; set; }

        // Payload til Salesforce
        public SfContactRow ContactPayload { get; set; }
        public SfContactRow BillingPayload { get; set; }
        public IEnumerable<SfContactRow> All()
        {
            var list = new List<SfContactRow>();
            if (ContactPayload is not null)
                list.Add(ContactPayload);
            if (BillingPayload is not null)
                list.Add(BillingPayload);
            return list;
        }
        public bool HasNone()
        {
            return ExistingContact is null && ExistingBilling is null && ContactPayload is null && BillingPayload is null;
        }
        public bool HasAnyPayload()
        {
            return ContactPayload is not null || BillingPayload is not null;
        }

        public bool HasNoContacts()
        {
            return ExistingContact is null && ExistingBilling is null && ContactPayload is null && BillingPayload is null;
        }
    }

}