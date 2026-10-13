using System;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace MigrateFokusToSF
{

    public class EmailHelper
    {

        public static string ValidEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return null;
            }

            string value = email.Trim();

            try
            {
                var address = new MailAddress(value);
                string domain = address.Host.ToLowerInvariant();
                string domainPattern = @"^(?=.{1,253}$)(?:[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?\.)+" + "[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])$";

                if(string.Equals(address.Address, value, StringComparison.OrdinalIgnoreCase) && Regex.IsMatch(domain, domainPattern))
                {
                    return email;
                }
                else
                {
                    return null;
                }
            }   
            catch (FormatException)
            {
                return null;
            }
        }

        public static string ConvertToInvalidEmail(string email, string name, string fallbackDomain = "uat-sf.invalid")
        {

            // Null/empty handling
            string e = email ?? "";
            e = e.Trim();

            if (string.IsNullOrWhiteSpace(e))
            {
                return $"{name}@{fallbackDomain}";
            }

            MailAddress addr = null;

            try
            {
                addr = new MailAddress(e);
            }
            catch
            {
                addr = null;
            }

            if (addr is not null)
            {

                string local = addr.User;
                string domain = addr.Host.ToLowerInvariant();

                // Strict-ish domain validation
                string domainPattern = @"^(?=.{1,253}$)(?:[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?\.)+" + "[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])$";

                bool domainIsValid = Regex.IsMatch(domain, domainPattern);

                if (domainIsValid)
                {
                    int lastDot = domain.LastIndexOf('.');
                    if (lastDot >= 0)
                    {
                        string withoutTld = domain.Substring(0, lastDot);
                        return $"{local}@{withoutTld}.invalid";
                    }
                }

                // fallback for unusual/invalid domains
                return $"{local}@{fallbackDomain}";
            }

            else
            {
                // Unparsable → clean local-part + fallback
                string local = e.Replace("@", "");
                local = Regex.Replace(local, @"[^A-Za-z0-9.!#$%&'*+\-/=?^_`{|}~]", "");

                if (string.IsNullOrEmpty(local))
                {
                    local = "user";
                }

                return $"{local}@{fallbackDomain}";
            }

        }

    }
}