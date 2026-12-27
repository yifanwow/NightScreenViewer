// 滑块已选部分的底色，主页和设置页共用
function paintSlider(slider) {
  const { min, max, value } = slider;
  const percent = ((value - min) / (max - min)) * 100;
  slider.style.background = `linear-gradient(to right, #5d4164 ${percent}%, #b9b9b9 ${percent}%)`;
}
