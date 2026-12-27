# For You feed

`GET /api/ForYou?currentPage=1&itemsPerPage=10` returns the caller's precomputed feed, best rank
first, as `PaginatedResult<PostDto>` (the same JSON shape as `GET /api/Posts`).

- **Auth**: a valid access token in the `Authorization` header. The user id comes from the verified
  token (`IAccessTokenVerifier`). Missing, expired or forged token: 401.
- **Paging**: `currentPage` >= 1 and `itemsPerPage` 1 to 50, otherwise 400. A page past the end is
  empty.
- **Data**: `recommended_posts`, written only by the external batch job
  (`python -m alsaqr_algo rank --write`). The API only reads it. The anon key cannot, so the ids and
  their count use the service-role client. Post details come from `vw_post_details` with the anon
  client.
- **Deleted posts** are left out, so a page can hold fewer than `itemsPerPage` posts.
- **Caching**: only the first page's ids and pagination, under `initialForYou_{userId}`, for up to
  10 minutes (5 without a request). Post details are read on every request. No API write changes the
  ids, so nothing evicts them; a new batch shows up within 10 minutes.
- **Empty feed**: a user the batch job has not ranked gets an empty page (`totalItems` 0), not an
  error. Clients should fall back to `GET /api/Posts`.

## Before deploying

Run `AlSaqr.Data/Entities/SocialMedia/sql/recommended_posts.sql`, and check that
`Supabase:ServiceRoleSecret` is configured. Without the table the endpoint returns 500.
