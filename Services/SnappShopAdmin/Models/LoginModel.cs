using Newtonsoft.Json;

namespace SnappShopAdmin.Models
{
    public class PreLoginModel
    {
        [JsonProperty("mobile")]
        public string Mobile { get; set; }
    }

    public class OtpLoginModel
    {
        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("mobile")]
        public string Mobile { get; set; }
    }

    public class OtpLoginDataModel
    {
        [JsonProperty("user")]
        public OtpLoginData_User User { get; set; }

        [JsonProperty("default_address")]
        public OtpLoginData_DefaultAddress DefaultAddress { get; set; }

        [JsonProperty("token")]
        public string Token { get; set; }
    }

    public class OtpLoginData_User
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("first_name")]
        public string FirstName { get; set; }

        [JsonProperty("last_name")]
        public string LastName { get; set; }

        [JsonProperty("status")]
        public int Status { get; set; }

        [JsonProperty("mobile")]
        public string Mobile { get; set; }

        [JsonProperty("national_id")]
        public string? NationalId { get; set; }

        [JsonProperty("gender")]
        public string Gender { get; set; }

        [JsonProperty("email")]
        public string Email { get; set; }

        [JsonProperty("has_password")]
        public bool HasPassword { get; set; }

        [JsonProperty("date_of_birth")]
        public string? DateOfBirth { get; set; }

        [JsonProperty("jek_user_id")]
        public int? JekUserId { get; set; }

        [JsonProperty("jek_analytics_id")]
        public string JekAnalyticsId { get; set; }

        [JsonProperty("jek_user_push_id")]
        public string JekUserPushId { get; set; }

        [JsonProperty("channels")]
        public List<string> Channels { get; set; }
    }

    public class OtpLoginData_DefaultAddress
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("address")]
        public string Address { get; set; }

        [JsonProperty("postcode")]
        public string? Postcode { get; set; }

        [JsonProperty("phone")]
        public string Phone { get; set; }

        [JsonProperty("latitude")]
        public string Latitude { get; set; }

        [JsonProperty("longitude")]
        public string Longitude { get; set; }

        [JsonProperty("house_number")]
        public object HouseNumber { get; set; }

        [JsonProperty("house_unit")]
        public object HouseUnit { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("is_default")]
        public bool IsDefault { get; set; }

        [JsonProperty("created_at")]
        public string CreatedAt { get; set; }

        [JsonProperty("out_of_services")]
        public bool OutOfServices { get; set; }

        [JsonProperty("area_ids")]
        public List<int> AreaIds { get; set; }
    }

}
