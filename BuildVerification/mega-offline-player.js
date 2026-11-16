if (location.protocol === "file:") {
  for (const video of document.querySelectorAll(".viewer-recording video[hidden]")) {
    const link = video.closest(".viewer-recording").querySelector(".viewer-video-link");
    if (link?.protocol !== "file:") continue;
    video.addEventListener("loadeddata", () => {
      if (video.videoWidth > 0) video.hidden = false;
    }, {once: true});
    video.preload = "auto";
    video.src = link.href;
  }
}
