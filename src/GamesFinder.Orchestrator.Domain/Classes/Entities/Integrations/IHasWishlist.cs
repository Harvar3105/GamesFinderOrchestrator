namespace GamesFinder.Orchestrator.Domain.Classes.Entities.Integrations;

// An integration whose platform has a wishlist that GamesFinder syncs.
public interface IHasWishlist
{
  const string WishlistElement = "wishlist";

  IntegrationWishlist Wishlist { get; set; }
}
